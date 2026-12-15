# Glory of Fableland — Unity → Godot Migration Guide

> **Audience:** Future AI agents (Claude Code, etc.) executing this migration step by step.
> **Principle:** Build a working prototype first (map + one character), then expand.
> **Reference:** Read `CLAUDE.md` for the Unity project architecture before starting.

---

## 0. Prototype 0 — DELIVERED & PLAYABLE ✅ (2026-07-03)

### Changelog
- **0.22.15** — **Wulin's first three colour-ink maps (GPT's work) land; 望月楼 re-cut and re-laid: every white gable to the west**
  (2026-12-16; the owner: "some buildings are mirrored, the white walls all go on the left, leave room between the willow and
  the houses on the right, arrange the rest by your eye, then push and merge").
  - **GPT's Wulin work, built in the ChatGPT app in the main checkout and never committed, is this commit's base:** 望月楼,
    吟竹阁 and 怀松观 (`Maps/bm_*.json`, `Tools/realm_maps/build_wulin_maps.py`), their studies in `Maps/Dev`, the BM editor kit
    (`Tools/realm_art/bm_objects.py`, `Assets/Objects/BambooMaze/`), the bamboo's rustle (`BambooRustleBehaviour`), the
    captures (`WulinShots`), `Docs/WulinMaps.gdd` and its README, the art ledger and GPT's caveats (retagged v0.22.15). Its
    scratch probe of the bamboo's rustle (`BambooTrial`) stays untracked in the main checkout.
  - **Each 望月楼 piece is cut at one scale** (`piece()` takes one measure; the high gable had stood at 0.59 of its painted
    width). **The east bank's three houses are mirrored in the cutter**, never in the map, so every white gable faces west.
    **Every landing is traced from the paint** (`roof()`), and a white wall's flat cap is a `ledge` on every house. The
    quay lip is now 18 m of the sheet's paving at one scale rather than 11.8 m stretched to 18; the far village is at one scale too.
  - **The map is 68 × 36 m (was 44).** With the white walls to the west the east roofs start 5–7 m behind their walls. The
    east court stands at the river: its tall cap (15.6 m) faces the west gable's roof (15.35 m) 12.06 m away over the
    arch. The willow stands at the east end with 2 m of air. The west bank's tiers alternate sides as they climb, from the
    stall to the gallery house, the gable, the white caps, the tower's gallery and its crown. Goals and nests are re-placed:
    5 ground and 7 flying nests.
  - **`WangyueCrossingCheck` (new)** drives the five fighters under the BM law on the map as built, both ways. No single
    press crosses; two presses always do (the second after 18–34 ticks). From every higher top, one press spent at any
    moment of the fall lands short. MapContentCheck, GoalPlacesCheck, ForegroundCheck, CollisionOverlayCheck,
    ObjectEditorCheck and RunWalkCheck pass; `dotnet build` is clean.
  - Open: 吟竹阁 and 怀松观 still carry stretched pieces from GPT's cut (bamboo_reed 0.73, young_grove 0.74, silver_falls
    0.65, jade_valley 0.80, distant_thicket 1.27, distant_canes 1.10, and 0.92–1.03 on the pine, the crag, the arch, the
    pavilion and the gate). Recutting them moves their traced landings and needs those maps re-checked.
- **0.22.14** — **The boss check passes at every frame pace; a boss's vault holds until she lands; v0.22.13 landed on `main`**
  (2026-12-14; the owner's "Yes, fix them").
  - **Seven lines of `BossFightCheck` failed on every run at a fixed pace of 4, 6 or 8 physics ticks a process frame** (v0.22.13's
    sweep). Six were the check's: each counted ticks to something that steps once a frame. **Three bosses' tells** ("she waited 0.53 s
    … her tell is 0.30 s") are judged on the boss's own tell clock: when she strikes it has run her whole tell, at the decision before
    it had not, and it kept the game's time (a decision comes every 0.15 s rounded up to whole frames, so the tell ends at 0.30, 0.33,
    0.40 or 0.53 s with the pace). **BOSS PumpKing's ring** ("rose 10.7 in a second") is timed by the frames' clock between two frame
    edges. **Pomegraknight's Blush cooldown** ("read 6.88 s") is read in its cast's cue: her timers run down at the end of the frame
    she casts in. **Q on a full ring** ("opened no prison") waits two frames after the empty-ring Q, not ten ticks: a tap is let go
    on the frame after its press, and the second tap had read as the same hold.
  - **The seventh was a game bug:** BOSS Cleopastar, cornered against a wall, "never got past" the player (4 and 8 ticks a frame), and
    on other runs needed a second vault. "flee" begins a vault, so her legs in the air were latched as "flee"'s, and when the 0.8 s
    ran out in mid-air she walked back toward the wall, against `FOES.gdd` §8 ("for 0.8 s and on until she lands"). BOSS Pixolotl
    has the same line. In both, a vault under way now names her legs in the air and keeps them until she lands; the corner probes
    hold the vault on her legs until she lands (`VaultWatch`).
  - **Proof:** `BossFightCheck` passes at the usual pace and at all seven fixed paces from 1 to 8 ticks a frame; the tells read
    0.30, 0.33, 0.40 or 0.53 s with the pace, each on the first decision the boss's tell allowed. At 8 ticks a frame one line is
    skipped, as it was written to be, and says so: the plant of a player's Pixolotl rewind (0.12 s) is over inside one frame
    (0.13 s). Eight deliberate breaks of the game each fail the new lines by name (a tell clock at half speed, a tell a decision
    late, no tell, a Blush cooldown 10 % short, a ring 10 % fast, Q on an empty ring opening a prison, and the old vault in each
    boss, at the usual pace too). `BossFightCheck` is 772 checks (was 765); all 40 checks green. Caveats filed in
    `fableland-headless-checks` (`timing.md`) and `fableland-foes-bosses`; `40-QA.md`.
  - v0.22.13 (`356bd9ee`) was merged into `main` and `LocalTimeScale` and pushed on the owner's "Merge and push".
- **0.22.13** — **The boss check's two flaky lines hold, and why they moved; v0.22.9–v0.22.12 landed on `main`** (2026-12-14; the
  owner's "Yes, fix it"; the check only, no game code).
  - **"her fight on The Royal Garden: in the fight she must slash, blush and spin (slash 0 …)"** failed once in a full run and passed
    alone right after. Since the dial (v0.22.5) a rest follows each attack: on that map BOSS Pomegraknight's first blow is either her
    tornado (all three moves 9.7 s later) or a seed (19.3 s), and the probe gave her ten seconds. Which comes differs from run to run
    of one build, and how often shifts with what the machine is doing (the slow one in 2 of the first 10 runs, 8 of the next 12, 7
    of the last 12). The probe now waits until
    she has done all three, at most 60 s, and prints how long it took.
  - **The cause, seen:** a brain decides in process frames, and at a check's 8× the number of physics ticks in a frame is the
    machine's. With the pace fixed (`--fixed-fps 480` … `60`: 1 to 8 ticks a frame) every measured line of the check is the same on
    every run, alone or beside two looping checks, and her fight is another fight at another pace (three of them between 1 and 5
    ticks a frame).
  - **"black prison walk-out: … walked out in 0.98 s; at 10.0 m/s it is 0.89 s"** failed in four runs over three sessions (0.98 or
    1.02 s; two of them known to be beside another Godot run): it timed the walk by its count of ticks, within four. It now holds
    the walker's middle stride inside (within 3 % of its speed) and where it is let go (not before its hit circle clears the border,
    not more than 0.2 s of walking past it), and prints where the ticks went. Its cause was **not** found (the walk is the same
    0.93 s at every fixed pace), and the late run did not come back: a walker made to stand five ticks mid-walk reads 1.02 s and
    passes.
  - **Proof:** twelve runs of the finished check, ten of them beside two other looping checks: all green (the slow order came 7
    times of 12; the walk always 0.93 s, no short stride), after twelve of the same with the walk-out line's first version; both
    lines pass at seven fixed paces from 1 to 8 ticks a frame. Three deliberate breaks of the game each fail the new lines by name: no slash, an exit test that
    ignores the hit circle, a walker slowed inside. `BossFightCheck` is 765 checks (was 763); all 40 checks green. Caveats filed in
    `fableland-headless-checks` (timing), with the fixed pace as a tool; `40-QA.md`.
  - **Found on the way, not mended:** the same sweep shows other lines of `BossFightCheck` that follow the frame pace: one fails at
    4 ticks a frame ("cleopastar's rules: cornered against a wall … she never got past them"), one at 6 ("black prison: Q on a
    full ring opened no prison"), seven at 8. None failed at the usual pace in this work. At a fixed pace of 240 the forty checks
    take 275 s instead of about twelve minutes and 38 pass (AudioCheck needs real time; one HudCheck line fails), so the usual pace
    stays the way a check is run.
  - v0.22.9 to v0.22.12 (`25055ac8`) were merged into `main` and `LocalTimeScale` and pushed on the owner's "Merge and push".
- **0.22.12** — **A run has three hearts: a fall returns to the map as it was before the fight; Esc restarts the level** (2026-12-14; point 2
  of the owner's brief of that day, by an Opus agent in its own worktree; `Docs/NODES.gdd` §2.2, `Docs/HUD.gdd` §4). The owner: "When the
  game just begin the player should have 3 lifes" and "if the player is killed during the fight and there still remain hearts, it will be
  returned to the last position of the map and the stamina to reach this point is returned (as if everything related to this fight didn't
  happen, but the player lose a heart. The player can also esc and restart the level, which will not cost a heart."
  - **Three hearts** for the whole run (`lives.hearts` in `Data/Balance/Shared/Story.json`, so a story's file may give fewer; none does),
    saved with it (`RunSaveData.Hearts`; an old save loads with its story's three). They show top left in a fight and top right on the map.
  - **A fall with a heart to spare** costs that heart and nothing else: "You fell. A heart is lost: 2 of 3 left.", then the map where the
    player stood before the step, that step's stamina back, the node unbeaten, nothing of the fight kept. It is the checkpoint written before
    the step, restored (`RunState.Hearts.cs`); the heart is written the moment of the fall, before the beat, so no quit or reload gives it
    back. The last heart's fall ends the run as before.
  - **Esc offers "Restart the level"**: the same fight from its start (the same seed, its clock full), no heart spent, nothing written.
    Not offered during the fall's beat or once the fight is won.
  - **The edges** (the agent's, marked in the GDD): a BOSS's timer running out is a fall like any other (it was immediate death); a zone-6
    mini-boss keeps its own defeat rule and costs no heart; the core spends a heart like any fight; the VOID taking the ground under the
    player ends the run whatever the hearts; a fall after an Eidolon Shelter's crossing wakes on the shelter with its Blessing unspent;
    TwistedReality takes only the last heart's kill; hearts are never won back; Testing, Practice and the Playtest are unchanged.
  - **A bug found and fixed:** after a load the next item made could take a held item's id (`HydrateSave` reset the item counter between
    counting the held items and the backpack's); a heart's return is a load, so it would have struck after every fall.
  - **Checks:** `GameStartCheck` 1,017 (was 942), `RunWalkCheck` 2,089, `FlowCheck`, `HudCheck`,
    `SaveBookCheck`, `TestingCheck` extended. **All 40 checks green** on the combined build. Deliberate breaks: 10. Caveats filed in
    `fableland-run-saves`, `fableland-headless-checks`, `fableland-dev-tooling`. Record: `Docs/_handoff/fix-lives.md`.
  - **For the owner to judge:** quitting or restarting a fight that goes badly costs nothing, so only a fall the player did not escape
    costs a heart; a lost mission timer (not a fall) still sends the player back with no stamina; a BOSS's timer as a fall; no hearts on
    the save book's pages yet; none of it played by hand.
- **0.22.11** — **The shelter's windows say less: a question mark by the title, a fighter is a button at the fire, the expected harvest
  under a slot** (2026-12-14; the owner's revision of v0.22.10's windows, by the same Fable agent; `Docs/NODES.gdd` §5.0c, §5.0d, §5.5).
  The owner: "the current description in the menu is too much. We had that "question mark" by the title design so when the cursor hover
  over the questionmark the explaination pops out. For fire spirits, we can further simplify the window, each protagonist is a button and
  when the cursor move over it and click, the spirit is used up. You wouldn't think that the player needs to overthink in healing which
  protagonist and even regret, right?" and "For plantation below the slot is the "expected harvest" and if the outcome is random just
  place "random" below".
  - **A "?" by every window's title** (`Scripts/UI/HelpMark.cs`; `ShelterPanels.TitleRow`): the fire's, the plantation's, a chest's, the
    altar's and Team Build's windows carry no paragraph; the explanation is out in a bubble only while the cursor is over the mark.
  - **Fire spirits: a fighter is a button.** Each member of the team is one button (face, name, HP, bar); the cursor lights it; a click
    gives it one spirit at once. No Give, Take back, Done or confirmation. What the next spirit would do stays on the button lightly (a
    pale stretch of the bar, "+45 HP" or "+24 HP · +15 max"). The last spirit closes the window by itself; one small button leaves early
    and says its price ("Leave the fire: 2 spirits will be gone"). The run takes the spirits when the window closes, so no save can hold
    a heal beside an unspent Blessing (an Eidolon Shelter crosses first).
  - **Plantation: one line under each slot:** the expected harvest ("4× A Weird Mushroom"), "random" where the harvest is drawn at harvest,
    "empty" under an empty slot. Seeds are planted from one row under the slots; a ripe slot is itself clicked. **No crop's harvest is
    random today** (`ItemLedger.RandomHarvests` is empty): the rule is there and checked, and which crop the owner means is open.
  - **Checks:** `RecruitShelterCheck` 5,095 (was 4,996), `GameStartCheck` 942. **All 40 checks green.** Deliberate breaks: 12. Caveats
    filed in `fableland-hud-ui`, `fableland-run-saves`, `fableland-dev-tooling`, `fableland-headless-checks`. Record: `Docs/_handoff/fix-hub.md` §10.
  - **For the owner to judge:** leaving the fire is one click with no confirmation; which crop is "random"; the room's prompt for the
    station in reach and the Blessing's confirmation keep their sentences; none of it played by hand.
- **0.22.10** — **The Transportation Hub: a sign on what costs stamina, fire spirits at the campfire, a chest in half the hubs, the ship's
  whetstone and anvil, the plantation's slots in a row** (2026-12-14; point 3 of the owner's brief of that day, by a Fable agent in its own
  worktree; `Docs/NODES.gdd` §5, §5.0a–c, §5.5, §11.3).
  - **A station shows that it will cost stamina.** The owner: "it should have some visual effects telling you that use this function will
    cost your stamina, like a some stars and dusts circling it. If you don't have stamina or you already used it then the stars will gone and
    the function gone pale." A tilted ring of gold dust and six stars circles the campfire, whetstone and anvil while they can be used; with
    no stamina, or once used, the ring is gone and the station is pale and closed (`StationCostSign`, `StationPale`). **A Blessing now needs
    1 stamina** (`blessing.staminaNeeded`; before, it could be used with none): a player who arrives at a hub on the last point finishes the
    day and uses it next morning.
  - **The campfire gives three fire spirits.** The owner: "provide 3 fire spirits, each recovers 30% max HP (1/3 excess turns to max HP), the
    max HP is the original HP (so for pomo it will be 200*30% = 60, always) … It must be allocated right now or those spirits will be gone."
    The fire opens a window: the spirits above, the active team's cards below, each saying what a spirit would do; Give, Take back, Done; a
    spirit left in hand is gone, and the window says so first. A spirit heals 30 % of the fighter's ORIGINAL max HP; a third of what
    overflows becomes that fighter's max HP for the run (saved; an old save loads). It replaces Rest.
  - **The ship has a whetstone and an anvil:** one sharpening between the two, at the day's cost, in every story (`ship.sharpens`,
    `ship.sharpenTakesTheDay`, numbers a story's file can change).
  - **A hub may hold a chest:** 50 % (`hub.chestShare`), decided by the run's seed on a stream of its own per hub (575 of 1,191 hubs
    measured); it offers by the sea chest's rules and stays opened in the save.
  - **The plantation shows real slots in a row**, in the room and in its panel: an empty slot with a dashed seed outline, a planted one with
    its crop as tall as it has grown and a pip per day; a ripe one glows.
  - All the numbers are in `Data/Balance/Shared/Story.json` (`blessing`, `hub`, `ship`), so a story's file changes them with no code.
    Everything new is drawn by code (placeholders marked `TODO(art)`): nothing was painted and nothing spent.
  - **Checks:** `RecruitShelterCheck` 4,996 (was 424), `GameStartCheck` 935 (was 858), `FlowCheck` 115. **All 40 checks green** on the
    combined build. Deliberate breaks: 19. Caveats filed in `fableland-run-saves`, `fableland-hud-ui`, `fableland-numbers-dictionary`,
    `fableland-headless-checks`. Record: `Docs/_handoff/fix-hub.md`.
  - **For the owner to judge:** a Blessing needing 1 stamina (`staminaNeeded: 0` restores the old rule); max HP grown by a spirit is that
    fighter's alone; the ship's one sharpening; the chest's pool and that the map does not show which hubs have one; the looks, all
    placeholders; none of it played by hand.
- **0.22.9** — **A body is in a soft volume while its ground point is inside it** (2026-12-14; an Opus agent in its own worktree). The owner, on
  deciding the windmill's balcony by the spot under the fighter's feet: "Thats a good idea and I think all softvolumn should be like that,
  only check the ground point rather than any parts of the protagonist". This supersedes their "Keep as built" of v0.22.8.
  - **The rule** (`Docs/MapObjects.gdd` §7, §7a; `Docs/Gameplay.gdd`; `SoftVolumeSet.Refresh`, `GroundPointRule`): for every soft volume and
    every body (fighters, BOSSes, foes), membership is the ground point's: the middle of the bottom edge of the body's collision box, lifted
    0.05 m; once in, a body stays in until that point is 0.05 m outside (`Data/Balance/Shared/SoftVolume.json`). The engine's overlap only
    lists the candidates; each tick the body decides from its own position. A moving volume carries a body by its velocity at that point.
    DBG draws every body's ground point, filled while it is in a volume.
  - **The windmill, measured:** on the balcony's middle a fighter stands 1.70 s between sails and a sail is over its feet for 2.79 s; at each
    end about 2.3 s and 2.2 s. A sail that covers the spot under its feet takes it (the overlap rule, unchanged) and **carries it round until
    it swims or jumps out**: the sails' soft tuning is now `gravityIndex` 0 and `gravityScale` 0 (with their old drop a fighter taken at the
    middle sank out of the sail in 0.15 s and fell under the balcony). No trembling in any passage.
  - **What else changes:** a crown, hay, a net or a sail over the head alone does nothing (92 places, 296 m of floor: one jumps one's feet
    in); the fishing nets, which hang 0.39 m over the floor, no longer slow a walker; from the side a body goes in half its width (0.75 m)
    later; a jump out of water clears more (the sea 2.6 m, was 2.1; swamp 1.5, was 1.1; bamboo 5.3, was 5.1: the engine's overlap used to
    brake a body one tick after its soles had left). No map had to change: no road or goal relied on the old catch (a survey of 57 maps;
    GoalPlacesCheck's and KhMapsCheck's reach models moved to the rule).
  - **Kits:** Cleopastar's star supported her when it was within 0.5 m of her box; by her ground point that was a 1 m disc, so its support
    is widened to 1.5 m (`shots.star.jumpVolume.radiusM`; the reach is about what it was: 7.1 m² against 7.3 m²). Pixolotl's bubble,
    Pomegraknight's seed, PumpKing's head and the flying stars are projectiles and unchanged; a liquid pool's burn is its own box test and
    unchanged. No volume keeps the whole-body test.
  - **Checks:** `OverlapRuleCheck` 262 (was 77: made-up-ground probes for a fighter, a BOSS and a crab from above, below and the side, still
    and moving, the edge margin, the windmill's rhythm and passages), `FlowCheck` 101. **All 40 checks green.** Deliberate breaks: 7. Caveats
    filed in `fableland-units-physics`, `fableland-map-editor-objects`, `fableland-headless-checks`. Record: `Docs/_handoff/fix-groundpoint.md`.
  - **For the owner to judge:** a body a sail takes rides for as long as it does not swim or jump out; the fishing nets no longer slow
    walkers (their shapes could reach the floor); the star's 1.5 m; the two 0.05 m numbers.
- **0.22.8** — **Wrap-up: v0.22.4–v0.22.7 landed on `main`; the windmill's balcony stays as built** (2026-12-14; docs only).
  - On the owner's "Merge and push", v0.22.4 to v0.22.7 (`a5402d44`) were merged into `main` and `LocalTimeScale` and pushed.
  - **The windmill's balcony** (`Docs/MapObjects.gdd` §7a): asked whether it should hold a fighter while the sails pass over it, the owner
    chose **"Keep as built"**: the sails, drawn in front, take a fighter off the balcony's middle. It is not to be made calm.
  - `HANDOFF.md` §0 corrected (its v0.22.7 note was written before the merge). No code, data or check changed.
- **0.22.7** — **The tsunami repainted and completed; the overlap rule cures the trembling on the windmill** (2026-12-14; points 1 and 2, the
  last two of the owner's brief of 2026-12-13, by two Opus agents in their own worktrees). With this all seven points are built.
  - **Point 1 — the tsunami** (`Docs/Gameplay.gdd` §A.6.1, `Docs/MapObjects.gdd` §9). The owner: "the tsunami is not looking good. Try to
    regenerate the spirit matching our current art style and complet its function." An audit came first (fifteen findings,
    `Docs/_handoff/fix-tsunami.md` §1): the wave floated 5 m over the sand with its top at 13 m, so nobody on the beach was ever hit; its
    picture curled the wrong way; it was freed at a fixed x made for the old 36 m arena; the event's `From` was ignored; the trigger tile
    worked only in the editor's Playtest; the storm restored the arena scene's navy over the map's own sky; its numbers lived in exports,
    constants and a C# table.
    **Now:** one painting in the Vanilla Kingdom's look (GPT Image 2.5, $0.06), 16 m long and as tall as the map's safe line (9 m), standing
    on the floor. Its water moves inside a fixed outline by a shader (`WaterFx`'s `surge`), with spray off the lip, mist at its foot and a
    roar while it crosses (`hazard`/`tsunami.wave`). The hitbox is the painted outline, down to the map's bottom (swimmers are hit). It comes
    from the event's side (mirrored for the west, with its shove and the wind), starts 2 m beyond its edge and is freed 2 m beyond the far
    one on any map; the cooldown counts from when it is freed; the sky returns to the map's own colours. One builder makes the trigger tile
    in a run and in the Playtest (`TsunamiTriggers`). Numbers: `Data/Balance/Hazards/Tsunami.json` (`TsunamiNumbers`). The old watercolour
    sheet is retired. Not built: the Loong's Palace ride (`Realms.gdd` §14 says what it still needs).
  - **Point 2 — the overlap rule** (`Docs/MapObjects.gdd` §7a; `OverlapRule.cs`, `MapDrawRank.cs`). The owner: "The moving soft volumn
    sometimes may make the player trembling, like when the player is on the platform of the windmill and the windmill pass by. We should
    define the overlap rule that if several block collide with each other the one that is shown outside define the rule, and the blocked rule
    will be omitted during the time." The cause: on the windmill's balcony the floor held a standing fighter while the sail's carry lifted it
    a fraction of a pixel and swimming's drop put it back, one tick each: its footing flipped 95 times in 5 s. (A body in two sails was also
    carried twice.) The rule: where a body is inside a soft volume and on or near a one-way and at least one of the two moves, the one drawn
    in front decides and the covered one is left out for that body while they meet, plus 0.1 s (`Data/Balance/Shared/Overlap.json`). "In
    front" is the map's real drawing order, stamped on every map collider. Solids never take part, two volumes still add up, and what stands
    still is unchanged: a survey of 57 maps finds the rule acting only on Windmill Hill, on the harbour's boats and crane net, and on the dev
    maps' windmills. The DBG overlay dashes what is left out for the player.
    **On the windmill the sails are drawn in front, so the middle of the balcony no longer holds a fighter while they turn** (a sail always
    touches a fighter there): the fighter is in the sail, swims and goes round with it; the balcony's ends still hold between sails. On the
    harbour a fighter on a boat's deck no longer dips in and out of the sea with every bob.
  - **Checks:** new `TsunamiCheck` (73) and `OverlapRuleCheck` (77). **All 40 checks green** on the combined build. Deliberate breaks: 10
    (tsunami), 7 (overlap). Caveats filed in `fableland-maps`, `fableland-units-physics`, `fableland-map-editor-objects`,
    `fableland-liquids-shaders`, `fableland-feedback-vfx-audio`, `fableland-headless-checks`. Records: `Docs/_handoff/fix-tsunami.md`,
    `fix-overlap.md`.
  - **For the owner to judge:** the wave's look; **whether the windmill's balcony should hold after all** (a calm balcony is a change to the
    windmill's data: sail shapes that start past the balcony, or an order override for it; the rule itself would stay); the storm's wind
    pushes fighters off perches for the whole crossing, and toward Sunset Beach's campfire; the lifeguard tower's roof edges sit at 8.9 m,
    under the 9 m safe line (only its ridge is safe).
- **0.22.6** — **The Hollow Yard rebuilt to the owner's four points** (2026-12-14; point 4 of the owner's brief of 2026-12-13, by a Fable agent
  in its own worktree). The owner: "龙庭院地图 中间的树没有在地上，然后地上似乎有什么东西会挡住岩浆的流动（当岩浆很高的时候）。另外中间的石柱比旁边
  的矮。旁边的下面也应该像中间的一样是机关。"
  - **The tree stands on the ground.** It stood on a mound of two ground cells (2 m wide) while its painted roots are 5.9 m wide: 1.9 m of root
    hung in the air either side. It now stands on a painted bed of its own roots (`kh.tree_root_bed`, 7 × 1.6 m) between the piers' feet. Only
    the 2 × 1 m under the trunk is a body, so the trunk still tops out 9 m over the dais and the low road stays closed.
  - **Nothing holds the lava back.** The same mound was the cause: two ground cells a metre high in a pool 0.6 m deep. The spill humped over
    it and it stood dry in the flood (a liquid's terrain is the ground cells). The tree's foot is now an object's body, which a liquid does not
    meet; the liquids' engine is untouched. The spill's sheet rests 0.02 m over the dais (1.02 m on the mound before).
  - **The middle wall is as tall as the side ones.** It was the viaduct with 1.8 m of its feet cut off to fit a 12 m dais. The dais is now 16 m
    (x 11–27, a new painting) and carries the whole viaduct: all three walks at h 13.41, no step.
  - **Machinery under the side ones.** The two half walls stand on the halves of a second clockwork block (`kh.yard_base_west` / `_east`: a
    flywheel running off the map's edge, an arch of pistons), in place of plain banks.
  - **What moved with it:** the channels (`east_channel` x 27–34, 28 m²; `west_channel` x 8–11, 12 m²), so the flood comes sooner: the east
    channel full 10.5 s after the first pour, the west 17.2 s, the cap 22.9 s (13.1 / 20.4 / 26.8 before), dry 44.5 s after the pour stops.
    The west bank is 8 m: its crab nest and the claim point at the wall's foot moved half a metre. `Docs/Liquids.gdd` §4.2 and §8, both
    Kingdom of Horror GDDs.
  - **Art:** three GPT Image 2.5 pictures (the dais, the bases, the root bed; $0.19), each with the settled pictures attached, each accepted
    on its first roll. Fixed beside it: `Tools/realm_art/kh_objects.py castle` had not run since v0.17.28 (a constant deleted by mistake).
  - **Checks:** `LiquidCheck` 46 (was 42: no ground cell in the pool, the spill lifted by no step, the pool one box; its state hashes are now
    all taken before the cap), `KhMapsCheck` 3550 (the walks of one family at one height; the tree's roots on ground or paint),
    `MapContentCheck` 5128. **All 38 checks green.** Deliberate breaks: one for each new assertion. Caveats filed in
    `fableland-liquids-shaders`, `fableland-maps`, `fableland-realm-art`, `fableland-dev-tooling`, `fableland-headless-checks`. Record and
    before/after pictures: `Docs/_handoff/fix-yard.md`, `fix-yard/`.
  - **For the owner to judge:** the look; the flood 4 s sooner (`pour.flowM2PerSec` 2.5 would give about 27 s again); the dais at 16 m of the
    map's 42; the tree's metre of lift on its root bed; and **the other Kingdom of Horror maps' trees still stand on the same 2 m mound with
    their roots in the air** (not touched: `kh.tree_root_bed` is a kind any map can lay, and KhMapsCheck's `Rooted` would hold it there).
- **0.22.5** — **Bosses rest between attacks: a measure and a dial for a boss's wish to attack; BOSS PumpKing throws one head** (2026-12-14;
  point 6 of the owner's brief of 2026-12-13, "several new bugs", by an Opus agent in its own worktree). The owner: "BOSS的攻击欲望太强了。比如
  现在的pumpking，一直在攻击，都没有给人接近的机会。还有Pumpking还是一次丢一个南瓜吧，每次丢的时候可以有些许的eps角度。我们需要一个系统来衡量BOSS的
  攻击欲望，在不同的难度和等级天数下，应该给不同的AI逻辑 … 现在还是把它当作一个决策模型".
  - **The measure** (`BossAggressionMeter`, on every brain; `Docs/FOES.gdd` §8.4b): the share of time spent attacking, the share under threat,
    attacks a minute, and the openings (stretches with no attack under way and no shot of the boss's in the air at the player): how many, their
    mean, the shortest, the longest. Debug mode's mission line shows each boss's setting and its measure.
  - **The dial:** setting = (the story's part + the node's + the day's) × the boss file's `boss.aggressionScale`, held to 0–1. The story:
    friendship 0.2, adventure 0.35, tribulation 0.5 (`bosses.aggression` in the story files; catastrophe and annihilation as tribulation). The
    node: a realm's 4-1 +0, a zone-6 gate +0.15, the core +0.25; the day, by foe level 1–8: 0 to +0.3
    (`Data/Balance/Shared/BossAggression.json`). What a setting means: at 0 a boss rests 3 s after every attack and starts one on a quarter of
    its decisions; at 0.2, 2.4 s; at 0.5, 1.4 s after bursts of two; at 1, 0.4 s after bursts of three.
  - **The gate** (`BossRestGate`, one on every rule set, `BossPacing.cs`): only rules of kind Attack wait for the dial; follow-ups, defence,
    upkeep and movement never do, so a resting boss still walks, chases, holds its perch, flees and pumps, and PumpKing still leaves in Soul
    Form when a player is in his face. No boss's rules were rewritten, only tagged. Fixed beside it: the Ferryman's, Asura's and Māra's melee
    rules now ask the magazine before they press (they pressed every 0.2–0.3 s while the kit refused most presses).
  - **BOSS PumpKing throws one head at a time** (it was three, 20° apart), each up to 3° off his aim (`brain.aimJitterDeg`), drawn from the
    fight's own seeded stream: from a tower a far throw can miss by metres. The hero's kit is unchanged.
  - **Measured** (headless, a player standing in reach; friendship, a realm's 4-1, days 1–10 = setting 0.2): PumpKing attacks 13 % of the time
    with openings of 2.6 s (2.4–3.2 s); before, his openings were 1.4 s, with three heads a throw. A player 12 m away who sets off when his head
    bursts reaches him in 1.0 s, and his next attack comes 2.9 s after the burst. At the top of the dial he attacks 22 % with 1.4 s openings;
    Pomegraknight goes from 36 % to 72 %. A fight is handed its story, node level and stream by `GameManager.Story` → `BossMission` →
    `BossArena` → `BossBrain.Attach`.
  - **Where a learned policy would go** (the owner: reinforcement learning later, a decision model now): in place of `BossRuleSet.Decide`,
    scored on this measure (§8.4b).
  - **Checks:** new `BossAggressionCheck` (98 checks, 16 bosses), `BossFightCheck` 763 (its rule probes run with the dial off, its arena fights
    with it), `BalanceCheck` 317 (50 files). **All 38 checks green** on the combined build. Deliberate breaks: 10. Caveats filed in
    `fableland-foes-bosses` and `fableland-headless-checks`. Record: `Docs/_handoff/fix-boss.md`.
  - **For the owner to judge:** every number of the dial; how the rests feel by hand (every number here is from a headless fight against a
    player who stands still); zone 6's bosses on their real arenas; debug and Practice fights are told as friendship; the story picker's words
    do not yet say that a harder story's bosses rest less.
- **0.22.4** — **The short jump is one smooth arc; no two foes alike; the haunted vine is a family of four plants** (2026-12-13; points 7, 3 and
  5 of the owner's seven-point brief "several new bugs", by two agents in their own worktrees: an Opus one for the jump and the foes, a Fable
  one for the plants). The other four points (the bosses' wish to attack, the tsunami, the overlap rule, the Hollow Yard) follow.
  - **Point 7 — the short jump** (`Docs/Gameplay.gdd` §A.2.4; `CharacterController.MoveFeel.cs`). The owner: "it seems to reach its top very
    quickly, with an extremely fast deceleration, and then starts to fall". v0.22.1 braked a let-go rise by up to 4 gravities so that every
    short press topped out at 0.6 of the jump. Now, from the release to the top, gravity is multiplied by one constant derived from
    `jumpTapHeightShare` (1.705 for 0.6): one steeper arc, Super Mario Bros.' rule with our held gravity kept; the top hands over to plain
    gravity. The held jump is unchanged (8.27 m, 61 ticks). A release seen on the tick after the launch is still 0.6; **a 0.1 s click now tops
    out at 0.72 and a 0.25 s hold at 0.89** (v0.22.1: 0.6 and 0.79), and no tick of a cut rise decelerates harder than 1.7 g (it was up to 4).
    `jumpReleaseBrakeMult` is gone: three numbers are left in `Shared/Fighter.json`'s `body`.
  - **Point 3 — foes of slightly different speed and size** (`Docs/FOES.gdd` §2a; `BaseFoe.Vary`): every foe a fight deals is one of its kind:
    a crab ±10 % speed and ±12 % size, a gull ±8 % and ±6 %, a soul ±5 % and ±8 % (`variety` in each foe's numeric file). Its picture, collision
    shapes, hit circle and contact reach grow together; a walker grows up from its feet, a flyer about its centre. Drawn from a stream keyed by
    the foe's own seed, so nothing else a seed deals moves (two maps' deals are pinned). Not varied: the boss stand-in, Destroy objectives, a foe
    placed by hand (a check's foe is its kind's).
  - **Point 5 — the haunted vine's family** (`Docs/KingdomOfHorror.gdd` §5.2a). The owner: several haunted vines of different heights, each with
    its own animation, not one turned this way and that; the small one a haunted bush. Four plants, each with its own three stills, two growth
    clips, numeric file, class and dictionary entry: **Haunted Bush** (1–2 m, 30 HP), **Haunted Briar** (to 4 m, 45), **Haunted Vine** (to 7 m,
    as it was, 60), **Great Haunted Vine** (to 12 m, 100). A vine's length decides its plant (`HauntedVines.For`, `HauntedVineFamily`), for a
    placed vine and a Vine Zone's alike; none is drawn mirrored; a body too thick for one plant is two different plants; a zone deals only the
    plants that fit a root. No map file changed: the castle's 4 m terrace vine is now a briar, and a seed's zones deal differently than before.
    Art: GPT Image 2.5 (three sheets, $0.23) and Rika (seven clips, 56 credits; 942 left); provenance in `Docs/_handoff/fix-vines.md` §3.
  - **Checks:** `MoveFeelCheck` 151 (was 146), new `FoeVarietyCheck` (66), `ObstacleCheck` 595 (was 337), `KhMapsCheck` 3547, `MapContentCheck`
    5124, `BalanceCheck` 312 (49 files), `DictionaryCheck` 60 entries. **All 37 checks green** on the combined build. Deliberate breaks: 13
    (jump and foes), 6 (plants). Caveats filed in `fableland-units-physics`, `fableland-foes-bosses`, `fableland-map-editor-objects`,
    `fableland-realm-art`, `fableland-headless-checks`. Records: `Docs/_handoff/fix-feel.md`, `fix-vines.md` (pictures in `fix-vines/`).
  - **For the owner to judge:** the jump under the hand (never played in a window; a quick click is now a little higher than 0.6, and a
    "how long a press still counts as a tap" number would bring it back); the plants' looks, names, spans and numbers (the briar's growth
    pops once, where Rika overshot twice); the foes' ranges.
- **0.22.3** — **The last of the eight: every map's goal places checked** (2026-12-13; an Opus agent in its own worktree; the owner's "4. Check
  each map, if their goals are set in the reasonable places"). With this the owner's eight-point brief is complete.
  - **The audit** (`Docs/_handoff/exp-goals.md`: a table per map): the 41 maps a run can be dealt, 580 goal points counted once per mission, each
    held to the rule now written in `Docs/MapCreation.gdd` §9 ("Where a goal may stand"): on walkable ground, in reach of the least able
    protagonist with the held jump, inside the map, not in a hazard or an unfair zone, not on a spawn or a nest, enough distinct points, spread out.
  - **Four points were wrong, and are moved** (in the builders, then rebuilt): on `kh_hollow_yard` the claim point stood 1 m from the player's
    spawn and the protect point 1 m from a crab nest (crabs were born touching the core); on `starfield_long_horizon` the summit's goal floated
    2 m over the summit.
  - **A bug in the arena, fixed:** each core of a Collection and each objective of a Destroy was drawn from all the points every time, so two
    could stand on one point (three cores on five points started with two on one point about half the time; a Destroy dealing four or five
    objectives onto a map's three points always stacked them). Each now takes a point nothing else holds, a moved core goes elsewhere, and a
    Destroy that runs out of its own points uses the map's other still points (`CombatMapBuild.FreeGoalPoint`, `SpareGoalPoints`;
    `GameManager.FreeLevelGoalPoint`). Still one random draw per item; a seed now deals different points than before.
  - **Left for the owner to judge** (pictures in `Docs/_handoff/exp-goals/`): `vk_windmill_hill` has four still places for a level-5 Destroy's
    five objectives (its claim points ride the sails); the Kingdom of Horror's trap maps put six goals in lava basins, by their design; on
    `forgotten_canals_of_the_sun` the three slowest protagonists reach five eastern points only through a hazard.
  - **Checks:** new `GoalPlacesCheck` (4540 checks, 580 goal points; eight deliberate breaks, each caught) and a picture tool,
    `Scenes/MapCreation/GoalPlacesShots.tscn`. **All 36 checks green.** The reach part of the check is a model: no point was walked to in real physics.
- **0.22.2** — **Two more of the eight: Practice opens on a list of battles; the editor's Playtest becomes a tool** (2026-12-13; two Opus agents
  in their own worktrees; the owner's "Yes you can summon opus for the rest problems, then merge and push"). Point 4 (map goals) follows.
  - **Point 5 — Practice opens on a list of battles** (`Docs/TestingMode.gdd` §5–§6; `PracticeListController`, `PracticePresets`,
    `Scenes/Testing/PracticeList.tscn`): the Practice icon and TEST under DBG open the list — eleven shipped battles (`Data/Practice/*.json`, in
    `TestSetup`'s own shape, read strictly: four realm bosses, the Ferryman's gate, the Unwritten and Māra, and one each of Collection, Protect,
    Destroy and Slaughter, each with a team and a build), then the player's own, the last fight, and a new battle. **Fight** plays one at once,
    **Edit** opens the editor page on it; a shipped battle edited is saved as the player's own copy; the editor's Back returns to the list.
    Found on the way and fixed: `MapEventRunner` leaked an Area2D per fight on Sunset Beach; the editor called a zone-6 gate's ordinary map "not
    made for Boss".
  - **Point 8 — the map editor's Playtest** (the owner confirmed: only there; `Docs/MapCreation.gdd` §7.1a): the fighter cannot die (an HP floor
    of 1; a fall out of the map puts it back at the spawn); a **statistics window** (`Scripts/UI/DamageStats/`: dragged by its title bar, folded
    by its button, kept on the screen) with *You deal*, *You take* and the puppet's damage in the last 5 s, the last 10 s and as DPS (a burst's
    damage over its length; a burst ends after 10 s with no damage, and its column clears); a **training puppet** placed at the fighter's feet
    (`TrainingPuppet`: 10,000 HP, never dies, back to full after 10 s, hit by every kit as a foe). `CueBus.TickLanded` is new: every hazard and
    status tick, exact and unmerged.
  - **Checks:** `TestingCheck` 467 (was 127), new `PlaytestCheck` (60). **All 35 checks green** on the combined build. Deliberate breaks: 10
    (practice), 9 (playtest). Caveats filed in `fableland-hud-ui`. Records: `Docs/_handoff/exp-practice.md`, `exp-playtest.md`.
  - **For the owner to judge:** the eleven battles' teams and builds are first guesses and none was played to its end; the puppet and the window
    are placeholders; the Playtest itself shows no HP; a click on the window is not a swing.
- **0.22.1** — **Five of the owner's eight points: DBG collision boxes, the jump by hold, the birds, movement tolerance, the dragon** (2026-12-13; the
  `game-start` session with three agents, each in its own worktree; the owner's "Continue on enhancing the game experience. You can summon sub
  agents to do in parallel"). Points 4 (map goals), 5 (practice presets) and 8 (the playtest's statistics) are not built yet.
  - **Point 1 — with DBG on, every collider is drawn** (`Docs/DEBUG_MODE.md` §13): one overlay node the debug manager adds to the running scene
    (`Scripts/Debug/CollisionOverlay.cs`), reading shapes from the tree; coloured by kind of area from **one table the map creator's overlays now
    read too** (`MapObjectArt.RoleColor`, `OverlayColor`, `MarkerColor`), with a legend. It only reads: no physics changes.
  - **Points 2 and 6 — the jump follows the hold, and small things no longer stop a fighter** (`Docs/Gameplay.gdd` §A.2.4;
    `CharacterController.MoveFeel.cs`; four numbers in `Shared/Fighter.json`'s `body`): a held jump is unchanged (8.27 m as the body moves it), a tap
    tops out at 0.6 of it (4.96 m), a longer hold in between. Only the keyboard gets the cut (`ICharacterControls.ReleaseCutsJump`); a brain's tap on
    a `VirtualPad` is still the whole jump. A lip up to 0.125 m is stepped over, a ceiling corner up to 0.2 m is passed by a move of just the overlap.
    `BossSenses.OnWall`, Māra's charge and the Ferryman's ram ask `BlockedByWall` now.
  - **Point 3 — the birds** (`Docs/FOES.gdd` §4; `Scripts/Foes/SeagullSky.cs`; `Foes/Seagull.json` → `spawn`): a height anywhere in 3–8 m over the
    nest (they flew on three lines: 3, 4 or 5 m, one of them off the map on Sunset Beach), 2 m from every gull already flying, sliding down under a
    ceiling or the map's top; no gull put down over another; a gull's mask is Ground alone; it turns round at a wall, rising ground and the map's
    edge in patrol and in the chase; a dive ends at the first solid thing it touches. No new random draw.
  - **Point 7 — the Lava Dragon** (`Docs/KingdomOfHorror.gdd` §5.7): its tail's hit circles are fitted to its picture (`tailCellsAt`: 99.6 % of the
    tail that is drawn; the row down its middle covered 82 %), and, the owner's answer, **"Hits restart the 10 s"**: stopped at its leftmost the tail
    does not turn, and a blow from either side starts its rest again (`blow.restartsRest`).
  - **Checks:** new `CollisionOverlayCheck` (96), `MoveFeelCheck` (146), `SeagullCheck` (209); `ObstacleCheck` 337. **All 34 checks green** on the
    combined build. Deliberate breaks: 13 (overlay), 13 (movement: 12 caught, one equivalent), 14 (birds), 3 (dragon). Caveats filed:
    `fableland-hud-ui`, `fableland-units-physics`, `fableland-foes-bosses`, `fableland-map-editor-objects`. Records: `Docs/_handoff/exp-dbg.md`,
    `exp-move.md`, `exp-birds.md`.
  - **For the owner to judge:** the jump's feel has not been played in a window; on the Vanilla Kingdom maps the gulls still live at cloud height
    (a nest height per map, in the maps' builder); map static bodies are on the Player layer as well as Ground or Platform (noticed by the overlay,
    not changed); each agent's own choices are listed in its record.
- **0.22.0** — **The game's start: a story, a ship, the map first; pointers to what is off the screen; the BOSS's look; a Practice icon** (2026-12-13; the
  `game-start` session; the owner's six-point brief, "we want to start with bug fixing, and improve the experience", and "Yes, add it").
  - **A run tells a story — its difficulty** (`NODES.gdd` §11.1). The new-game bubble first asks "This is a story about ……": friendship (as the game
    was: choose 1 of 3 items, one free enchantment), adventure (one item, not chosen), tribulation (that, and no enchantment); catastrophe and
    annihilation are told as tribulation until they are written, and say so. Then the kingdom, with a left arrow at the bottom left back to the
    stories. What a story gives is numbers (`Data/Balance/Shared/Story.json`, `Data/Balance/Stories/*.json`, `StoryNumbers`, `StoryTable`,
    `RunState.ShipRules`): "don't hard code those options". Even the picker's words are made from them. Saved as `RunSaveData.Story`; absent = friendship.
  - **A run starts aboard a ship** (§11.2–§11.3). It opens on the map with the ship at sea off the home realm and every level-1 town ringed in
    gold; a click lands it: it drifts in, a lane joins it to the town, and its room opens. The ship is a shelter of its own kind
    (`ShelterKind.Ship`): a sea chest (the story's items, dealt by the seed), an enchanting altar that enchants once without a Blessing of Shieldon
    (the story's count), the team board, a lantern, the gangway. It stays on the map, can be walked back to, and falls to the VOID with its town. It
    is the run's own addition to its map (`MapGraph.AddShip` after the generator, `MapSaveData.Ship`), so no seed's map moves and a run from before
    it has none. Its lane ashore (`MapGraph.MooringOf`) never leaves its realm's land; measured over 600 maps, about 1 landing in 15 crosses a road
    and 9 of 4,206 run over another pin (a known rough edge).
  - **Every load opens on the map, and a save never holds a fight** (§7.5; the owner: "another chance to challenge a level"). The run is written
    before the step into a fight (`RunState.CheckpointBeforeFight`); quitting a fight whose goal has not resolved writes nothing (the pause menu
    reads "Leave the fight & Quit" and says so); Continue wakes on the map as the run stood before the step. A fall cannot be quit out of. A v0.21
    save made inside a fight wakes on the node the player set out from. `_pendingBattleResumeNodeId` and the resumed-battle path are gone.
  - **Pointers at the screen's edge** (`HUD.gdd` §7): to a Collection's cores, the core to defend, a Destroy's objectives, a Slaughter wave's last
    three foes, and the boss (larger, with its face). A mission says where its goal is (`Mission.CollectGoalMarks`); the arena hands the HUD the
    marks in the player's own realm as places on the screen (`GameManager.PushGoalPointers`, `Hud.SetGoalPointers`, `GoalPointers`); a chip never
    sits on a part of the HUD.
  - **The BOSS's look** (`HUD.gdd` §3, `FOES.gdd` §8.2; `BossLook`): its face on the boss bar and on its pointer turned to look left and shaded; a
    realm boss's body shaded on the field (`CharacterController.SetBaseTint`). A placeholder for the shader.
  - **A Practice icon on the title page** (`MainPage.gdd` §5, brief 16): third in the row, it opens the Testing setup for every player; the screen
    is titled PRACTICE, and a practice fight's pause menu reads "Back to the setup". TEST under DBG stays.
  - **Bugs fixed:** a hub or an event node that the VOID took that night never flickered, and Finish the Day never warned there; a shelter's
    lantern or Blessing never gave the VOID's warning anywhere. One rule now says what falls tonight (`VoidSchedule.IsFlickering`, `FunctionFalls`;
    `RunState.GroundFallsTonight`) and every door that ends a day asks with it. Found in this work's own review before it shipped: the pause menu
    opened during the fall's beat (a quit there would have undone a death); the boss's face was drawn beside its pointer chip. Caveats:
    `fableland-run-saves`, `fableland-overworld`, `fableland-hud-ui`, `fableland-headless-checks`.
  - **Checks:** new, `res://Scenes/Run/GameStartCheck.tscn` (858 checks). `HudCheck` 360 (the boss's look; the pointers on a bare HUD and in a
    real boss fight, the Black Prison); `TestingCheck` 127 (a real fight of each other kind: the marks and the pointers; the practice pause menu);
    `MainPageCheck` (the Practice icon); `SaveBookCheck` 117, `FlowCheck`, `Zone6Check`, `RunWalkCheck` updated for the new start. 58 deliberate
    breaks, each caught (seven only after the checks were mended). Build 0 warnings, 0 errors; all 31 checks green on the finished build, run twice.
  - **Mine, for the owner to confirm or change** (`NODES.gdd` §11.4, `Docs/_handoff/game-start.md` §5): adventure gives one unchosen item, not none;
    tribulation is adventure and no enchantment; the chest's pool of six; the first game is asked its story too; the room opens by itself after
    the landing and has no Blessing; the step ashore is a fight; only realm bosses' bodies are shaded; Slaughter marks a wave's last three foes; a
    fall cannot be quit out of.
- **0.21.5** — **Wrap-up: v0.21.4 landed on `main`; BOSS Sifu Pangda waits for his rework** (2026-12-13; the
  `realm-bosses` session; the owner's "Not now. BOSS Sifu use a default BOSS for now, that character needs rework. Let's wrap up here.").
  - **No code changed.** The Banboo Maze already fields the default boss, the stand-in BOSS PumpKing
    (`BossTable.ForWorld` falls back to `StandIn` for a world with no realm boss row), and beaten there he brings Sifu
    Pangda.
  - **Docs:** the record's §10 (the line pauses; what is open); `HANDOFF.md` §0; `Sifu Pangda.gdd` (status: needs
    rework); `FOES.gdd` §8.1 (the Banboo Maze keeps the stand-in; whom beating him recruits, as `NODES.gdd` §4.5 says);
    `10-DESIGN.md` TBD #2; `00-OVERVIEW.md` §2. v0.21.4's "not merged" lines now say it landed (main and
    LocalTimeScale, not pushed).
  - **Checks:** build 0 warnings, 0 errors; HudCheck 124 and MainPageCheck clean (the version label), DictionaryCheck PASS
    (2853); no code changed since 0.21.4, whose 30 checks were green.
- **0.21.4** — **BOSS Cleopastar: Starland's 4-1 is fought against its own hero** (2026-12-13; the `realm-bosses`
  session; the owner's "Do Pixolotl next, then Cleopastar").
  - **The boss** (`FOES.gdd` §8.3d, `Cleopastar.gdd` v3.3): `BossCleopastar : Cleopastar` (`Scripts/Bosses/Cleopastar/`),
    `Scenes/Bosses/BossCleopastar.tscn`, `BossTable.Cleopastar` (SL), `Data/Balance/Bosses/Cleopastar.json` with
    `BossCleopastarNumbers` (a `brain` block, `ruleCooldowns`). Her notch, the Eye of Ra every 8 s (the hero's 12), was
    chosen by the rule and is the owner's to change; `decreeMinStars` 1 was set by measuring. A sniper: legs ride / dive /
    vault / flee / approach / hold; hands ult / laser / flare / sun / decree / star, with a 0.3 s tell. Riding her Duat
    she sees the battlefield through its projection (`SeeFromDuat`), not through `BossSenses`.
  - **Her kit:** `CleoStar` takes its thrower's side when `Thrower` is set (trigger, blast, graze, jump volume, tape,
    cues: `AimBySide`); `CleoSun` catches and absorbs only its side's stars; a Tab-in Cleopastar adopts only her side's
    stars, sun and blackhole; a white hole bursts stars only for its side's Cleopastar (`IsHers`); `Side` on the sun and
    the hole; views for a brain (`StarInFlight`, `Stars`).
  - **Her realm:** `RealmTable.Sources` gives `boss_cleopastar` the Duat, so the arena builds it before her fight (it was
    built at her first gate, a hitch); the Duat's dictionary entry and its numbers tree name her; BossFightCheck holds
    every realm boss to its hero's realms, and her gate probe fails when the gate has to build the Duat.
  - **Dictionary:** `Bosses/Cleopastar.json` (new); Starland's realm entry names her (it named BOSS PumpKing);
    Cleopastar's, TwistedReality's, Yukai's Rope's and the Duat's entries link her.
  - **Checks:** all 30 green on the final build: BossFightCheck 761 (16 bosses), RecruitShelterCheck 422, RunWalkCheck
    2074 (one fewer: Starland's capital is its own hero's), BalanceCheck 263 (40 files), DictionaryCheck PASS (2853),
    the other 25 as at v0.21.3; both of her realm row's mutants fail by name; build 0 warnings, 0 errors.
    `Scenes/Dev/BossCleopastarShots.tscn` saves her fight's frames.
  - **RecruitShelterCheck** expects BOSS Cleopastar at Starland's 4-1 (it pinned the stand-in); `NODES.gdd` §4.5 names
    the realm bosses and takes its stand-in example from the Banboo Maze (the stand-in beaten there brings Sifu Pangda).
  - **Seven caveats:** five in `fableland-foes-bosses`, one in `fableland-kits-combat`, one in `fableland-headless-checks`.
  - **Docs:** `FOES.gdd` §8, §8.1, §8.2, §8.3d; `Cleopastar.gdd` v3.3; `NODES.gdd` §4.5; `HUD.gdd`; `10-DESIGN.md`; `40-QA.md`;
    `00-OVERVIEW.md` §2; `HANDOFF.md` §0; the record's §9.
- **0.21.3** — **The two lines merged: BOSS Pixolotl (0.19.3) with the liquids and the foreground (0.20.0–0.21.2)**
  (2026-12-13; the `realm-bosses` session, on the owner's "Merge"). A merge commit: `main` at 0.21.2 into
  `claude/sad-goldstine-d02ccc` at 0.19.3. The two lines touched seven files in common, all text: the version trio,
  this section, `HANDOFF.md` §0, `00-OVERVIEW.md` §2's date line, and the top of `fableland-headless-checks`'
  premises-and-proof file (both sides' caveats kept, newest first). No code conflicted. Also: `00-OVERVIEW.md` §2's
  line on the five worlds without a kit is back in its Worlds bullet (0.21's edit had left it under the foreground's),
  and the record `Docs/_handoff/realm-bosses.md` says 0.19.3 is merged. 0.20.0–0.21.2's entries said
  "not merged, not pushed": they were merged and pushed at 0.21.2.
  - **Checks:** build 0 warnings, 0 errors; all 30 headless checks exit 0 on the merged tree (scratch HOME; the tree's
    fingerprint the same before and after the run): BossFightCheck 686 (15 bosses), StatusCheck 98, BalanceCheck 258
    (39 files), DictionaryCheck 2778 PASS, CleopastarCheck 68, HudCheck 124, MainPageCheck clean, PixolotlAnimCheck
    264, PixolotlKitCheck 75, PomeCheck 27, SaveBookCheck 116, AudioCheck 1272, FeedbackCheck 248, VfxCheck 1879,
    SoulCheck 72, LavaTrapCheck 71, LiquidCheck 42, LiquidLabCheck 52, ColliderStudioCheck 27, ForegroundCheck 532,
    KhMapsCheck 3391, MapContentCheck 5117 (565 tile kinds), ObjectEditorCheck 111, ObstacleCheck 332, FlowCheck 100,
    RealmCheck 44, RecruitShelterCheck 421, RunWalkCheck 2075 (7 worlds), Zone6Check 115, TestingCheck 90.
- **0.21.2** — **Windmill Hill's real slopes: ground that climbs is one mass** (2026-12-12; the `dynamic-water`
  session, on the v0.20 branch; merged and pushed at 0.21.2).
  - **The owner:** asked "Shall I give Windmill Hill real slopes, as its blueprint asked?" — "Yes, real slopes".
  - **The map:** Windmill Hill is its blueprint's hill: a flat foot each side (7 m), slopes of 1 in 2 (x 7 to 19,
    37 to 49), a plateau at 6 m. The two 3 m steps are gone. A pine stands at each slope's foot with a hut before
    its outer roots, the cypresses 1 m in from the plateau's edges, the hay cart at the east slope's foot before
    the hut, the crab nests half way up each slope, the spawn at the west slope's foot. The other nine maps are
    unchanged, byte for byte.
  - **The rule:** a column is raised where its exact top (its cells', or its slope's hidden `ground` solid)
    stands over the walking line, and columns whose tops meet are ONE stretch — so ground that climbs without a
    wall is one face from foot to foot (`FaceRun.TopPx` over the line too). A wall still ends a stretch and
    stands open; a level top off the rows is cut along its own line.
  - **The look:** the pile's strip stays where it is and is cut along the ground's line (`GroundFace.Rise`); a
    **crest** of the strip's own sunlit top lies along that line, each column upright (`GroundFaceDef.Crest`);
    where the pile under the line is the same picture, a **root** covers the seam and the apron's bright top, and
    fades in at a slope's foot so the walking line runs into the hill (`Root`, `RootOverM`). The hill's face is
    now one stretch 6 m tall (`vk.rocks_rise`, the apron's own strip: `vkf_rocks_tier.png` is gone); an end piece
    keeps its own height (`EndRows`).
  - **Found on the way:** the first tier over a walking line showed the apron's own stones (a tier's strip is the
    top of its apron's picture and both started at the same place along it; shipped in v0.21.1 on Windmill Hill
    and in the Royal Garden). A band of tiers now starts `(band + 1) · TierStep` along its strip.
  - **A body on a slope is drawn on it** (`SlopeStance`, held by `CharacterController` and `BaseFoe`): a body's
    box rests on one corner on a slope, and its sprites are drawn lower by how far the ground lies under the
    middle of its base (one ray a physics tick; the sprites' own draw offset; nothing but the picture moves).
    Found by filming a LIVE fighter on the new hill (`MapScreenshot -- --walk=east`): walking down, it floated
    over the slope with the sea under its feet. True of every slope since v0.10.11; the hill made it the main
    path.
  - **A turned top is a wall.** The cart was first parked on the east slope, turned to it. Its one-way bed turned
    with it, and a tilted one-way stops whoever walks up into its low end: the fighter could not climb the east
    slope from its foot (found by the check's walk back, not by any picture). The cart stands level at the foot;
    `ObjectMap.place` refuses to turn a thing with a top to stand on, and ForegroundCheck holds every Vanilla
    Kingdom map to that and walks the hill both ways.
  - **Art:** no new painting. The crest and the root are cut by code out of the strip (`vk_front.crest`, `root`).
- **0.21.1** — **Where parts meet: the hill's pile of boulders, softened ends, a beach that goes down into its sea**
  (2026-12-12; the `dynamic-water` session, on the v0.20 branch; merged and pushed at 0.21.2).
  - **The owner, on v0.21.0:** "Take the windmill for example why don't you use what's in the concept figure, the
    pile of stone? … the connection between different parts are verticle corners, which is not nature. I understand
    that when putting those blocks we put block by block, but is there anyway to make the transition more natural?
    Also the beach, the right side is just sea and it should be performed like the water front and then the water
    level gradually drop into the sea in a slope, rather than current water tank."
  - **The hill:** raised grass ground is the concept's pile of boulders in 3 m tiers (`vk.rocks_tier`), and Windmill
    Hill stands on the same pile under its walking line (`vk.rocks`, the map's `Front`). Three more sheets, $0.18.
  - **Ends and seams:** a tier's open end gets an end piece (a heap of boulders; a buttress on the terrace walls of
    the Bell Terraces and the Royal Garden), one tier tall, at the end's foot, lapping into its face, mirrored for
    an east end — scenery behind the fighters, the collision stays the block. A strip of plants lies along every
    tier's foot. Each band of tiers shows its own stretch of the strip, the same from terrace to terrace
    (`GroundFaceDef.Ends`, `EndLapM`, `Foot`, `TierStep`; a map's `Front.Bare`).
  - **Slopes:** a face follows its ground down a slope under the line, cut along the slope's line (a hidden solid
    tagged `ground`; `FaceRun.TopPx`); a wall still ends it. The hidden steps under a slope no longer count for the
    walking line (found by the check's made-up ground: the shipped beach passed by one column).
  - **The open sea:** Sunset Beach's sand goes down from x 62, meets the sea at x 65 and reaches the sea bed at x 69.
    The wave's edge sweeps up the sand to the shore; from there the strand's own sea lies over the sunken sand, in
    front of the swimmers (`GroundFace.SeaOf`, `SeaSheet`; `over`, `sea_hide`, `dip_x`, `dip_y`, `sea_m`, `shore_x`
    in the shore effect), and the pool keeps only its surface (`StillLiquid.Open`, `veil`). A still liquid's picture
    is shaped to its bed (`StillLiquid.Shape`, `beds`).
  - **Tools:** `ForegroundCheck -- --plans` prints every map's plan; `MapScreenshot` films another view (`--from`),
    stands the protagonist anywhere (`--hero`) and shows a map as a whole-map look leaves it (`--drain`).
  - **Checks:** ForegroundCheck 474 (26 more mutants, all killed); the full suite's numbers are in `HANDOFF.md` §0.
  - **Not built:** a slope over the walking line (a ramp up to a terrace), a beach whose sea lies west.
- **0.21.0** — **The foreground: under the walking line the ground shows its face, on all ten Vanilla Kingdom maps**
  (2026-12-12; the `dynamic-water` session, on the v0.20 branch; merged and pushed at 0.21.2).
  - **The owner:** "In the front view we see the sea wave on the beach which is very beautiful … I still want to start
    designing it, and you lead the design"; on the mock-ups, "looks good, let's fix the design and populate to the rest
    maps in VK realm. You might need to draw extra figures … same to the concept style". Design:
    `Docs/Art/RealmStyleBible.md` §2.9; engine: `Docs/MapCreation.gdd` §1.3; method: `RealmRepaintPipeline.md` §10.8.
  - **Ground faces** (`GroundFaces`, `GroundFacePlan`, `GroundFace`): under a map's walking line (found from the map:
    the lowest level four dry columns share) the battlefield's ground is drawn from the front, on solid ground only,
    after the tiles and before the objects; a raised terrace's ground is a wall in 3 m tiers; ground under a liquid
    stays the cut and shows its bed; a map may say otherwise (`Front`: `Apron`, `Riser`, `Line`, `Shift`). Seven
    strips for the Vanilla Kingdom's five ground kinds.
  - **Living faces:** the strand (`WaterFx` shore: wet sand, two trains of waves, the realm's painted foam along a
    computed edge, lace, shallows in the generated sea's strokes, the sun's path) and the meadow (`sway`).
  - **One sheet of water:** the water before a quay or a bridge is the basin's own, at its level, in one picture
    (`StillLiquid.Also`, waves in the map's space, `Liquids.gdd` §8.4); the mirror lies on it.
  - **The ten maps** (`build_vk_maps.py`): the walking line 6 m over the bottom edge everywhere (the harbour and the
    canal 7 m), figures on two front layers (`figure`: `Front` at parallax 1, `Foreground` at 1.2), boats and posts
    standing in the water, water fronts with mirror and foam; no existing object's id moved. The castle's corner
    leaves are sunk under the walk's line. The Liquid Lab refuses the face.
  - **Art:** eight sheets through the API ($0.50): three in-place faces, dry-stone tiers, four sheets of four
    figures; `Tools/realm_art/vk_front.py` cuts them (17 new figure tiles, 565 tile kinds in all).
  - **Tools:** `MapScreenshot --pan` films the camera travelling a map's floor.
  - **Checks:** new `ForegroundCheck` 389 (twelve mutants, all killed). All 30 headless checks green:
    RunWalkCheck 2076, MapContentCheck 5116, BossFightCheck 618, KhMapsCheck 3391,
    DictionaryCheck 2705, VfxCheck 1879, AudioCheck 1272, LiquidLabCheck 52, LiquidCheck 42,
    the rest as before.
  - **Caveats:** five in `fableland-maps` (runtime), five in `fableland-maps` (building), six in `fableland-realm-art`,
    three in `fableland-liquids-shaders`, one each in `fableland-dev-tooling` and `fableland-headless-checks`.
- **0.20.2** — **Toxic, the acid's status; the Liquid Lab's check; every check green** (2026-12-12; the
  `dynamic-water` session and its subagent; merged and pushed at 0.21.2).
  - **Toxic** (KNOWLEDGE.md, Hazards / statuses; `Data/Balance/Shared/Statuses.json`): the third stack status, at most 16
    stacks, leaving as damage like OnFire's and Frozen's; a body under it deals 0.2 less (the integrator's choice,
    `Liquids.gdd` §13). `ToxicStatus`, `AddToxicStack`, `HasToxicStatus`, `ToxicStack`, `Hazard.Deliver(toxicStack)`,
    `FeedbackState.Toxic`, `status.toxic`, a green tint, VFX and audio rows. Acid delivers it: 2 stacks every 0.25 s in
    its pool and its full stream (the owner's numbers).
  - **Checks:** new `LiquidLabCheck` 52 (twelve mutants, all killed) and `StatusCheck` 98 (its mutation script is written,
    not run: the usage window ended). All 29 headless checks green: BossFightCheck 618, RunWalkCheck 2076,
    MapContentCheck 4976, KhMapsCheck 3391, DictionaryCheck 2705, VfxCheck 1879, AudioCheck 1272, BalanceCheck 253
    (38 files), FeedbackCheck 248, LiquidCheck 42 (the yard's times unchanged), the rest as before.
  - **Caveats:** eight in `fableland-liquids-shaders`, one in `fableland-dev-tooling`, one in `fableland-headless-checks`.
- **0.20.1** — **One surface for every liquid: water, swamp water and acid beside lava; spouts; the Liquid Lab**
  (2026-12-12). `LiquidSurface` (pools as boxes with waves and rings; `clearShare`, `causticShare`, `bubbleShare`,
  `surfWave…`, `rippleM`), `Water.json`, `Swamp.json`, `Acid.json`, a basin's `fill`, `core.spout`, `StillLiquid` (a soft
  volume with the prop `liquid`; the Vanilla Kingdom's three water volumes are drawn as Water),
  `Maps/Dev/liquid_lab.json`, `Scenes/Liquids/LiquidLab.tscn`. `Liquids.gdd` v0.20 (§7a, §7b, §8.2, §8.3, §12, §13).
- **0.20.0** — **The generated sea** (2026-12-12; the owner: "water right now is just a background, without any
  movement. We want it to move, and generate the wave"). `WaterFx` kind `ocean` (`WaterFx.Ocean.cs`) on the six Vanilla
  Kingdom sky plates: brush strokes, a swell, the sky on the far water, the sun's path, all from numbers
  (`RealmRepaintPipeline.md` §10.7); `ripple` in the same strokes; `MapScreenshot --film`.
- **0.19.3** — **BOSS Pixolotl: the Forgotten's 4-1 is fought against its own hero** (2026-12-12; the `realm-bosses`
  session; the owner's "Do Pixolotl next, then Cleopastar").
  - **The boss** (`FOES.gdd` §8.3c, `Pixolotl.gdd`): `BossPixolotl : Pixolotl` (`Scripts/Bosses/Pixolotl/`),
    `Scenes/Bosses/BossPixolotl.tscn`, `BossTable.Pixolotl` (TF), `Data/Balance/Bosses/Pixolotl.json` with
    `BossPixolotlNumbers` (a `brain` block). Her notch, RANIBOBER every 10 s (the hero's 15), was chosen by the rule
    and is the owner's to change. A zoner: legs call / vault / flee / approach / hold (in the air the takeoff rule
    keeps them); hands ult / rewind (trap, pop, escape) / overcharge / volley, with a 0.3 s tell.
  - **Her kit:** `PixolotlBubble` takes its thrower's side (mask, hits, rewind side, pop cue), and a Pixolotl adopts only
    her side's bubbles; her arrival's damage takes `DamageDealtMultiplier`; views for a brain (`ShiftHeld`,
    `Overcharged`, `SkillsIdle`, `BubblesAtHand`, `LastTimeBubble`).
  - **Shared:** `BossMark` (the red placeholder mark of every hero's boss; BOSS Pomegraknight uses it). BossFightCheck's
    size probe reads a boss's role; BOSS Pomegraknight's stand-in check finds a realm with no hero boss in the pool.
  - **Dictionary:** `Bosses/Pixolotl.json` (new); the Forgotten's realm entry names her; Pixolotl's, TwistedReality's
    and Yukai's Rope's entries link her.
  - **Checks:** BossFightCheck 686 (her eleven probes, `BossFightCheck.Pixolotl.cs`), RunWalkCheck 2075, BalanceCheck
    238, DictionaryCheck 2778, HudCheck 124, FlowCheck 100, PixolotlKitCheck 75, PixolotlAnimCheck 264, FeedbackCheck
    248. `Scenes/Dev/BossPixolotlShots.tscn` saves her fight's frames.
  - **Five caveats:** two in `fableland-foes-bosses`, two in `fableland-kits-combat`, one in `fableland-headless-checks`.
  - **Docs:** `FOES.gdd` §8, §8.1, §8.2, §8.3c; `Pixolotl.gdd` v1.8; `HUD.gdd`; `10-DESIGN.md`; `40-QA.md`;
    `00-OVERVIEW.md` §2; `HANDOFF.md` §0; the record's §8.
- **0.19.2** — **Every boss at 0.8 of its pace; merged and pushed** (2026-12-12; the `realm-bosses` session; the owner's
  "Let's do 0.8x slower, then merge and push", then "Every boss at 0.8×" when asked which bosses).
  - **Pace** (`FOES.gdd` §8.2): `boss.gaitScale` is 0.8 in all fourteen boss files (it was 0.6 for a hero's body and 1 for
    the Ferryman, Asura and Māra): BOSS Pomegraknight 8 m/s, BOSS PumpKing and zone 6's stand-ins 6.4 m/s, the Ferryman
    and Asura 8 m/s, Māra 2.4 m/s. Sizes unchanged. The placeholder boss crab (a foe) keeps the crab's walk.
  - **Her legs** (`FOES.gdd` §8.3b): "chase" also runs when the player is in her reach but too steep above or below her
    for her slash's cone (`CouldStrike`): she jumps up or drops through to them. At 8 m/s she had stood idle on the Royal
    Garden, on a one-way rail just above the player, for the rest of the fight.
  - **Checks:** BossFightCheck's pace rule is "one pace for every boss, each slower than its kit". BossFightCheck 618,
    RunWalkCheck 2076, FlowCheck 100, HudCheck 124, BalanceCheck 233, DictionaryCheck 2705, all green. One caveat in
    `fableland-foes-bosses`.
  - **Landed:** v0.19.0–v0.19.2 fast-forwarded onto `main` and `LocalTimeScale` and pushed.
- **0.19.1** — **Bigger, slower bosses and the HUD from the owner's sketch** (2026-12-12; the `realm-bosses` session, the
  owner's message after v0.19.0).
  - **Bosses** (`FOES.gdd` §8.2): every boss in a hero's body is 1.5 × its size and runs at 0.6 of its pace; new keys
    `boss.sizeScale` / `boss.gaitScale` in every boss file; `CharacterController.SetBodyScale` (feet kept, `HitRadius`,
    `Feet` and `Crown` scaled) and the body trait `GaitScale` (running, air, soul flight; not swimming);
    `BossSenses.Feet` / `TargetFeet` / `Rise`; her stall jump (`brain.stallSec`, `stallMoveM`).
  - **HUD** (`Docs/HUD.gdd`): `BossBar` (face in the middle, HP to both sides, item circle, blow effects, debug numbers),
    `HpGauge` (the HP ring and the bar's fills, with the chip), `LivesHearts`, `UiSkin` (realm folder, then the main
    realm's, then the default); `Mission.BossBar` / `BossBarState` replace the boss mission's secondary bar;
    `HpBlockBar` and `icon_item.svg` removed; 18 default SVGs.
  - **Checks:** HudCheck 124, BossFightCheck 615 (a size-and-pace probe; ledge probes by the feet), RunWalkCheck 2076,
    FlowCheck 100, BalanceCheck 233, DictionaryCheck 2705, KhMapsCheck 3391. `BossPomegraknightShots --hurt-boss`.
  - **Eight caveats:** five in `fableland-hud-ui`, three in `fableland-foes-bosses`.
  - **Docs:** `HUD.gdd` (new), `FOES.gdd` §8.2, §8.3b, §8.6, `Pomegraknight.gdd`, `PumpKing.gdd`, `10-DESIGN.md`,
    `20-ENGINEERING.md`, `40-QA.md`, `50-ART-AUDIO.md`, `00-OVERVIEW.md` §2, `HANDOFF.md` §0, the record's §5–§6.
- **0.19.0** — **BOSS Pomegraknight: the first realm boss that is its world's own hero** (2026-12-12; the
  `realm-bosses` session, started by the `kh-traps` lead; the owner's "Yes, as proposed", 2026-12-11).
  - **The rule** (`FOES.gdd` §8.2, TBD #2 closed): three times the hero's HP, 0.6 of its damage, BOSS PumpKing's poise
    and ring, one notch on its signature; the rest is the hero's.
  - **BOSS Pomegraknight** (`FOES.gdd` §8.3b): `BossPomegraknight : Pomegraknight` on the Foe side, a rule brain (legs
    stick, chase, face; hands grenade, tornado, blush, seeds, slash; a 0.3 s tell), `Scenes/Bosses/BossPomegraknight.tscn`,
    `Data/Balance/Bosses/Pomegraknight.json` (600 HP, ×0.6, 0.4 / 0.25, Blush every 7 s, a `brain` block),
    `Data/Dictionary/Bosses/Pomegraknight.json`, and `BossTable.Pomegraknight`, the Vanilla Kingdom's row: its 4-1 is
    fought against her on the Royal Garden or the Castle Sea Wall. A placeholder red mark tells her from a player
    Pomegraknight.
  - **Checks:** `BossFightCheck.Pomegraknight.cs` (her numbers, each rule on a stage, the fight on both arenas to the
    recruit); BossFightCheck 547, RunWalkCheck 2076, BalanceCheck 233, DictionaryCheck 2705, all green. Pictures:
    `Scenes/Dev/BossPomegraknightShots.tscn`.
  - **Two caveats** (`fableland-foes-bosses`): a height rule needs a bound across; a boss that leaves its perch at once
    is read on its first tick.
  - **Docs:** `FOES.gdd` §8, `Pomegraknight.gdd`, `10-DESIGN.md` TBD #2, `30-DATA-AND-BALANCE.md`, `00-OVERVIEW.md` §2,
    `HANDOFF.md` §0 (with the lead's three fixes: v0.18.4's landing, the archived editor saves, the Royal Garden's
    "Boss." paragraph in `VanillaKingdomMaps.gdd` B2).
- **0.18.4** — **The KNOWLEDGE split merged, the owner's compact VK maps landed, the roadmap current** (2026-12-11; the
  `kh-traps` session, after the project review the owner asked for; their "Yes, with the split").
  - **KNOWLEDGE split:** `claude/eloquent-rosalind-ffad82` (v0.18.2) merged; v0.18.3's six caveats moved from
    `KNOWLEDGE.md` into `fableland-maps` (building-maps) and `fableland-map-editor-objects`, as one mixed section;
    `Tools/knowledge/check_split.py` OK.
  - **The compact VK maps:** the owner's choice of 2026-12-01 (all four compact copies of S2, L2, H2, B2), first
    committed as `4081caa` on a side branch that never reached main, done again on main's `build_vk_maps.py`: the
    compact builders build `vk_harbour_quay`, `vk_market_day`, `vk_bell_terraces` and `vk_royal_garden` (equal to the
    compact copies but for id and name; the other six VK maps rebuild byte for byte), the `*_compact` files are gone,
    the larger builds retired. `VanillaKingdomMaps.gdd` §6 and its decisions log.
  - **Docs:** `00-OVERVIEW.md` §2 is the current state and the next steps (it stopped at v0.11); `HANDOFF.md` §0.
  - **A caveat** (`fableland-dev-tooling`): a version number taken by two branches hid an unlanded owner's choice for
    ten days; list `git branch --no-merged main` before landing.
- **0.18.3** — **The Kingdom of Horror's trap maps: five maps, each around a lava machine** (2026-12-11; the `kh-traps`
  session; the owner: "The feature of this world is Trap … we need 5 maps in total including the boss fight"). 0.18.2 is
  kept for the KNOWLEDGE split (`claude/eloquent-rosalind-ffad82`), not landed here.
  - **Lava machines** (`KingdomOfHorror.gdd` §5.8): `lavaTrap` (idle → warn → pour → cool; strike, touch or clock; a blow
    may stop it) and `trapPlate` (a glowing root that sets off the machine its prop `machine` names). Four machines with
    numeric files (`Data/Balance/Obstacles/{WitchCauldron,PumpkinFurnace,LavaWheel,LavaGargoyle}.json`) and dictionary
    entries; each is a liquid source while it pours (`Liquids.gdd` §8.1). New check: `LavaTrapCheck`.
  - **Art**: four concepts and five parts sheets by GPT Image ($0.57; `Tools/realm_art/khg_traps_prompts.json`), cut by
    `kh_objects.py traps` into seven kinds: the cauldron and its pot, the furnace and its jaw, the wheel, the gargoyle and
    its jaw, three trip roots.
  - **Maps** (`KingdomOfHorrorMaps.gdd` §3c): L1 The Witch's Cauldron, S1 The Pumpkin Furnace, X1 The Lava Wheel designed
    again under their ids; H1 The Hollow Yard kept; the boss map gains two Lava Gargoyles over its side courts, half a
    turn apart, and a rock inside. The five first KH maps moved to `Maps/Retired/`: the realm deals exactly five.
- **0.18.2** — **KNOWLEDGE.md by topic** (2026-12-11; a side session of the `gamedev-agent-skills` session; the owner,
  on the split page: "Approved"). `KNOWLEDGE.md` keeps only its Conventions, the core every session still reads (19 KB,
  word for word but three pointers that said "below"). Its 1,069 caveat bullets in 338 sections moved word for word into
  seventeen project skills, `.claude/skills/fableland-*/`, which load when a task touches their topic; the six biggest
  topics spread over two or three `references/` files by sub-topic. 27 sections that mixed topics are split bullet by
  bullet, each part under its own title with a line naming the skills that hold the rest. `Tools/knowledge/`: the topic
  map, the one-time splitter and `check_split.py`, the proof that every old bullet sits in exactly one topic file under
  its section's title (it fails on five deliberate breakages). The bug-fix and reading rules in `CLAUDE.md`, `AGENTS.md`,
  `00`/`20`/`40`/`60`, `T20` and `HANDOFF.md` §5 point at the topic skills; old "KNOWLEDGE v0.x.y" citations stay and
  resolve by `grep -rn 'v0.x.y' .claude/skills/`. `.gitignore` lets `.claude/skills/` in, in the same three lines as
  v0.18.1. No game code change.
- **0.18.1** — **Gamedev skills, adapted to Fableland** (2026-12-11; the `gamedev-agent-skills` session; the owner:
  "装这个", "好，写进去", then "把一部分有conflict的地方改了"). 24 skills from gamedev-skills/awesome-gamedev-agent-skills
  (`38c4a02`, Apache-2.0) are copied into `.claude/skills/`. Fifteen open with an "In Fableland" section that binds their
  advice to our code — numbers in numeric files, `Controls`, `Units`, `DetRandom`, per-fighter hit-stop, the capped
  autoloads and the cue bus, the save book, our map format and checks, the realm art method — and `game-feel`'s own shake
  camera and `Engine.time_scale` hit-stop are replaced by pointers to `ShakeCamera2D` and `ApplyHitStop`. `.gitignore`
  now tracks `.claude/skills/` and `.claude/settings.json`; the latter switches off the owner's user-level plugins of the
  same skills in this project. `CLAUDE.md` says ours wins; provenance and licence in `Tools/gamedev_skills/`. No game
  code change.
- **0.18.0** — **Liquids, lava first: finalized** (2026-12-11; the `liquids` session; the owner on the polished look:
  "定稿"). The series v0.17.29–v0.17.31 built the liquids, and this closes it. Design `Docs/Liquids.gdd`, record
  `Docs/_handoff/liquids.md`.
  - **A liquid is an identity:** a numeric file (`Data/Balance/Liquids/Lava.json`: `sim`, `flood`, `still`, `look`). A
    second liquid is a second file and no code.
  - **Flooding, it is gameplay particles** that burn and carry a body in proportion to the particles on it. **At rest,
    it is pools in basins**, each a soft volume to wade in and burn in. The two are joined by volume, with a cap and
    a drain.
  - **Drawn as the owner asked**, after Where's My Water?: particles only, fuzzy edges, trails, near ones fused; the
    realm's painted lava colours, a hot heart and its own light.
  - **The Hollow Yard:** the dragon's pour fills the east channel (13.1 s), spills across the dais into the west
    channel (20.4 s) and floods the lower floor to its cap (26.8 s). Struck back, it drains, dry in 52.4 s.
  - **Open, the owner's:** merging and pushing; my choices in `liquids.md` §2 (the drain at 1.5 m²/s, a spill climbing
    the tree's one-cell mound, lava in front of the fighters, 26.8 s to flood), kept as built.
  - **Follow-up:** the sheet across the dais is still a little thick and shows vertical bands.
  - **Checks, on the final state:** build 0 warnings 0 errors; MapContentCheck 5425; BossFightCheck 500; RunWalkCheck 2142; TestingCheck 90;
    BalanceCheck 204; DictionaryCheck 2411; HudCheck 35; ObstacleCheck 332; SoulCheck 72; KhMapsCheck 3352;
    LiquidCheck 42; ObjectEditorCheck 111.
- **0.17.31** — **The lava's look, polished once** (2026-12-10; the `liquids` session; the owner on v0.17.30's
  pictures: "先打磨"). Play is unchanged: only `look` and `LiquidView` moved, and LiquidCheck measures the same run.
  - **The realm's painted lava gives the colours:** `khc_lavafall.png` the stream (`edgeColor` → `color` → `hotColor` →
    `coreColor`), `khc_lava.png` the depth (`deepColor` and its reds).
  - **A stream** is hot from its rim to its heart, streaked along its fall; its trails are longer (`trailSec` 0.09), so
    a thinning fall no longer necks into beads. A sheet running along a floor is drawn `flatShare` 0.55 as tall.
  - **A pool** is deep red, streaked sideways, under a hot skin (`skinM`) whose surface is a bright line. Sparse cooled
    plates (`crustColor`) drift on it, rimmed with light, in place of the dark blotches.
  - **Its own light:** a glow pass under the body lights the stone around it (`glowColor`, `glowShare`, `glowM` 2 m).
  - New `look` keys: `edgeColor`, `hotColor`, `coreColor`, `crustColor`, `flatShare`, `glowM`, `skinM`,
    `streakShare`. Docs: `Liquids.gdd` §3 and §7, `Docs/_handoff/liquids.md` (the pictures replaced by the polished
    ones; v0.17.30's are in `bab3607`).
  - **Checks:** build 0 warnings 0 errors; LiquidCheck 42; BalanceCheck 204; DictionaryCheck 2411; ObstacleCheck 332;
    KhMapsCheck 3352; RunWalkCheck 2142.
- **0.17.30** — **The Hollow Yard's lava is a liquid: a stream of particles, pools in basins, joined by volume**
  (2026-12-10; the `liquids` session; the owner: "像小鳄鱼爱洗澡那种，给粒子加上毛毛的边和拖尾 … 粒子之间比较近的话就融合成一起").
  - **Gameplay, `LiquidWorld`** (`Scripts/Gameplay/World/Liquids`):
    - particles stepped on the physics tick: gravity, viscosity, rest spacing √area, cohesion; ground cells; a spill
      climbs a one-cell step;
    - a body takes the `flood` in proportion to the particles on it (fire stacks, carry), the soul nothing;
    - basins with levels, overflow to a spill or to the basin over them, a cap, and a drain while nothing pours;
    - a pool is a `SoftVolume` sized to its level.
  - **Map:** the marker `core.basin` (the editor marks it `B`); `MapLiquids` builds a world for a map with a source or
    a basin.
  - **The dragon:** its jaws are a source (`pour.liquid`, `flowM2PerSec`, `spoutMps`, `spoutDeg`); `DragonPour` and its
    hazard column are gone.
  - **The look, `LiquidView`:** metaballs, Where's My Water?'s way.
  - **The Hollow Yard:** three basins (east 36 m², west 16 m², the floor 25.2 m² to a cap 0.6 m over h 0). It starts
    dry, so its reach model is unchanged.
  - **Measured:** the stages at 13.1, 20.4 and 26.8 s at 3 m²/s; dry 52.4 s after the pour stops; peak 236 particles
    of 320; 82 µs a step; 0 bytes a tick.
  - **Docs:** `Docs/Liquids.gdd` (new; the research with its sources); `KingdomOfHorror.gdd` §5.7;
    `KingdomOfHorrorMaps.gdd` §3b; `40-QA.md`; CLAUDE.md's verify line; six KNOWLEDGE caveats;
    `Docs/_handoff/liquids.md` with the pictures sent to the owner (`Docs/_handoff/liquids/`).
  - **Checks:** build 0 warnings 0 errors; LiquidCheck 42 (new); BalanceCheck 204 (29 files); DictionaryCheck 2411;
    ObstacleCheck 332; KhMapsCheck 3352; MapContentCheck 5425; RunWalkCheck 2142.
- **0.17.29** — **A liquid is an identity with a numeric file; the push of v0.17.28 is written down** (2026-12-10; the
  `liquids` session, on the owner's "这四点都挺好的 … 数值都先按这个做吧"). `Data/Balance/Liquids/Lava.json` (`sim`, `flood`,
  `still`, `look`), `LiquidNumbers`, a row in `BalanceRegistry.Liquids`; a second liquid is a second file and a row.
  **Corrected:** `HANDOFF.md` §0 and the 0.17.28 entry said origin's `main` was still v0.17.17 and that the push
  waited; v0.17.28 `53e7985` was pushed on 2026-12-10 and `main`, `LocalTimeScale` and origin are at it. **Docs:** T60
  §2's tree. **Checks:** build 0 warnings 0 errors; BalanceCheck green (the series' run: 204 checks, 29 files).
- **0.17.28** — **The Lava Dragon is in the dictionary, and how it runs is a numeric file** (2026-12-10; the `kh-art`
  session; the owner: "ok push，add to dict, and merge"). An entry's numbers come from a numeric file (T60 §5), so the
  mechanism's balance numbers moved out of its object kind: `Data/Balance/Obstacles/LavaDragon.json` (`tail`: 8 steps
  of 13°, a step a second, 10 s of rest; `blow`; `pour`), `LavaDragonNumbers`, a row in `BalanceRegistry.Obstacles`;
  `LavaDragonBehaviour` reads it, and the kind keeps only the measures of its art. The entry:
  `Data/Dictionary/Foes/LavaDragon.json`, among the foes as the vine and the tree are; `DictionaryRegistry.Mechanisms`
  names it by its object kind and its behaviour, and both checks hold it. Its picture, the whole dragon with its tail
  raised, is written by the cutter (`Assets/Sprites/Obstacles/LavaDragon/lava_dragon.png`). **Docs:**
  `KingdomOfHorror.gdd` §5.7, T60 §2, one KNOWLEDGE caveat, `kh-art.md` §8a and §9 (the liquids proposal, with
  `kh-art/liquids_plan_hollow_yard.jpg`: a talk, nothing built). **Checks:** build 0 warnings 0 errors; DictionaryCheck 2411 (50 entries, 7 among the foes); BalanceCheck 199 (28 files); ObstacleCheck 331; KhMapsCheck 3352; MapContentCheck 5422; ObjectEditorCheck 111; RunWalkCheck 2142; TestingCheck 90. **Merged:** `main`
  and `LocalTimeScale` fast-forwarded to it, and **pushed on 2026-12-10: `main`, `LocalTimeScale` and origin at
  `53e7985`** (corrected in v0.17.29; this entry first said the push waited for the owner's word).
- **0.17.27** — **The Hollow Yard is the map the owner drew; a growing plant is a platform; the Lava Dragon is a
  mechanism** (2026-12-10; the `kh-art` session; the owner, with a pen sketch: "庭院这个地图就改成三个这样的背景墙吧，左右分别是
  半个… 树和藤蔓都改成只要没有长到最大就可以成为一个platform… 这个龙我希望变成可交互内容，需要单独实现… 评价下我的设计？然后实现").
  **Plants:** `HauntedObstacle` strikes nobody while it grows and lifts a fighter of the player's side standing over
  an upward tip; come to rest it strikes whoever touches it (`IsPlatform`, `Rides`, `Carries`). **The dragon:**
  `LavaDragonBehaviour` (behaviour `lavaDragon`, with `DragonTailTarget` and `DragonPour`): its tail, the kind's part
  `tail`, turns one of 8 steps of 13° a second toward the place where it pours; a blow turns it a step away from the
  striker; struck to its leftmost it rests 10 s; the pour is the first kit's fall drawn tile by tile and the game's
  lava hazard over it. The lava's rise is not built (the owner's liquids task). **Art** (2.5 Sunburst, $0.10):
  `KHF-KH-DRAGON-PARTS` (body and tail, a hub on each) and `KHF-KH-DAIS` (a clockwork dais). **Kit:** `kh.lava_dragon`
  again (body + tail part + the mechanism), `kh.viaduct_west`, `kh.viaduct_east`, `kh.viaduct_mid`, `kh.dragon_dais`,
  `kh.hanging_cage_long`: 112 kinds. **Backgrounds:** a kind tagged `background` takes no room from a rule zone
  (`ObjectKind.BackgroundTag`, `RuleResolver.BuildRealOccupancy`). **The map:** `kh_hollow_yard` is 42 × 30 m, three
  walls (a half at each edge), a dry channel 4 m deep either side of the dais, the tree under the arch, two cages;
  `KhMapsCheck` reads it (bottom −5, far end x 36) and lets a mechanism's trigger be; `KhMapShots` takes
  `--at=SECONDS`. **Docs:** `KingdomOfHorror.gdd` §5.2, §5.3, §5.7, §7.2; the maps GDD §2, §3b; `kh-art.md` §8;
  six KNOWLEDGE caveats; the vine's numeric notes and both dictionary entries. **Checks:** build 0 warnings 0 errors; KhMapsCheck 3352; MapContentCheck 5422; ObstacleCheck 331 (27 new: the ride, the dragon); ObjectEditorCheck 111; RunWalkCheck 2142; BossFightCheck 500; DictionaryCheck 2357; BalanceCheck 193; SoulCheck 72; TestingCheck 90; HudCheck 35.
  **Not pushed:** the commit is on `claude/kh-art-f1bd9c`; a push waits for the owner's word. **Spend:** $0.10 (API
  $1.24 of $4.00).
- **0.17.26** — **The Hollow Yard's gate is a haunted tree and its dragon stands on one building** (2026-12-10; the
  `kh-art` session; the owner, allowing the push: "不是有树吗，那么大的藤蔓为什么不换成树？" and "部件之间的链接仍然不是很流畅… 完全
  没有构成一个有机整体，就像是直接把积木铺起来而已"). The 3 m gate vine on the low bridge is a haunted tree (`B.tree`, 9 m over
  the deck). The dragon's wall, two bridge sections on six stacked column pieces, is `kh.dragon_viaduct`: one sheet
  painted whole (`KHF-KH-VIADUCT`, 2.5 Sunburst, $0.06), two piers each one shaft, their arches and the wall-walk,
  16 × 14.8 m, its walk at h 12 (the saddle h 16.5, the cage h 13.5). The kit is 107 kinds. The owner's third point
  is the next task, their plan to come: liquids made again (particles for a pouring liquid, live noise for a
  flowing or still one); recorded in `kh-art.md` §7, nothing started. **Docs:** `kh-art.md` §7, the maps GDD §3b,
  HANDOFF §0, one KNOWLEDGE caveat. **Checks:** build 0 warnings 0 errors; KhMapsCheck 3420; MapContentCheck 5439;
  RunWalkCheck 2142; BossFightCheck 500; ObstacleCheck 304; ObjectEditorCheck 111; DictionaryCheck 2357. **Pushed:**
  the branch `claude/kh-art-f1bd9c` (v0.17.18–26), on the owner's "可以push". **Spend:** $0.06 (API $1.14 of $4.00).
- **0.17.25** — **The Kingdom of Horror's five maps are the ones edited again from its objects** (2026-12-10; the `kh-art`
  session; the owner on the five drafts: "可以，替换"). `Tools/realm_maps/build_kh_redo.py` writes `Maps/kh_drowned_path`,
  `kh_hanging_wood`, `kh_hollow_yard`, `kh_mire_to_gate` under their old ids and edits `horror_pumpkings_castle.json`
  in place (its Battlefield untouched; idempotent); `Maps/Drafts/` is removed; `build_kh_maps.py` keeps its helpers and
  refuses to write. **`KhMapsCheck`** holds the new maps (its table's far ends: x 56, 60, 45, 66) and walks them: OK,
  3421 checks. What it and MapContentCheck made right: every platform top of the kit is one level line (`kh_objects.py`
  `top`: the median of the paint, not its bumps); the Grinning Gate is picture over a wall of ground cells; in H1 the
  braziers left the only ground path (the reach model could not pass them under the tower's passage), the stepping
  stones in the lava are low blocks and the tall columns picture (`kh.stone_column`: a 2.2 m top beside a 9 m gate
  let a jump clear it), the low bridge's body is solid (the channel's bed was a way round the gate), the destroy
  points stand on the hoardings and the Vine Zones are 6 m high (a zone with a marker in it had no room to deal two
  vines); in X1 a destroy point left the Vine Zone. `KhMapShots` shoots the new maps by default. Known limit, recorded:
  the reach check walks a swinging, a sinking or a springing top as a top at rest. **Docs:** `kh-art.md` §7 and its
  table, `KingdomOfHorrorMaps.gdd` §3b (the maps in the game), `KingdomOfHorror.gdd`, HANDOFF §0, four KNOWLEDGE
  caveats. **Checks:** build 0 warnings 0 errors; KhMapsCheck 3421; MapContentCheck 5446; RunWalkCheck 2142 (7 worlds); BossFightCheck 500 (13 bosses); ObstacleCheck 304; ObjectEditorCheck 111; DictionaryCheck 2357; SoulCheck 72. **Spend:**
  none. **Open, the owner's:** the first kit's retirement; a push.
- **0.17.24** — **The Kingdom of Horror's other four maps are edited again, as drafts** (2026-12-10; the `kh-art` session;
  the owner on the pilot map: "对，做其余四张"). `Tools/realm_maps/build_kh_redo.py` builds `L1`, `S1`, `X1` and `B1` beside
  `H1`, each from the realm's objects, each round one subject with the sky and its moon behind it, each road harder:
  **L1 The Drowned Path** (64 × 30 m) runs through the Hollow Giant's arch, its water 18 m wide either side with
  stones that hold and lily pads that sink, a swinging walkway up to two boughs over the gate; **S1 The Hanging Wood**
  (68 × 32 m) hangs the Great Lantern over its middle flat, its top the middle of a high road of three walkways that
  swing and a bridge that gives way, with brambles on the path between its three haunted trees; **X1 From Mire to
  Gate** (72 × 42 m) ends at the Grinning Gate, the gate's vine in its mouth, by a cage swinging in a tree and a
  rotten bridge onto its crown; **B1 PumpKing's Castle** keeps its Battlefield layer byte for byte and changes its
  backdrop (the two bands of repeated castles dropped, the Pumpkin Keep behind the bailey wall). New in the builder:
  `lay` (tops laid west to east with stated gaps), `water_art`, `quiet_sky`, `boss_castle`. All five drafts build and
  draw in the engine with an empty log. They are in `Maps/Drafts/`, outside the pool, until the owner says they take
  the old maps' places; `KhMapsCheck` has not walked them (its table is the old geometry's). **Docs:** `kh-art.md` §7
  (each design, what moved after the first pictures), both KH GDDs, HANDOFF §0. **Checks:** build 0 warnings 0
  errors; MapContentCheck 5559; KhMapsCheck 3178; BossFightCheck 500 (the pool is unchanged). **Spend:** none.
- **0.17.23** — **The haunted vine and the haunted tree wear the settled look** (2026-12-10; the `kh-art` session). Their
  three growth stages were painted from the second round's flat key picture and read as another game beside the new
  kit and the pilot map. **Painted again:** `KHF-KH-VINE-STAGES`, `KHF-KH-TREE-STAGES` (GPT Image 2.5 Sunburst,
  transparent, $0.13), each from the first round's own sheet of the plant for the paint and the old stage sheet for
  the three shapes. **Made again:** the four Rika growth clips from the new stills (`rika.py run … --force`, the same
  prompts and seeds, 32 credits, 1030 → 998), keyed, read by height, graded to the stills and joined as before. The
  vine: 58 of 63 frames kept (28 + 30), stage 2 on frame 27, 59 px to 134 to 236. The tree: 61 of 64 frames kept (32 + 29), stage 2 on frame 31, 58 px to 147 to 233. **Tools:** `khd_stages.py` separates stages whose branches reach over each other's
  columns; `khd_growth.py --show` takes a folder outside the repo. One number in the game:
  `HauntedVine.SlimmestAcross` 0.75 → 0.6 (the new vine is stouter for its height). **Docs:** `kh-art.md` (the table, the spend, §7), `RikaAnimation.md` §12, both KH GDDs, HANDOFF §0.
  **Checks:** build 0 warnings 0 errors; ObstacleCheck 304; KhMapsCheck 3178; MapContentCheck 5559; DictionaryCheck
  2357; ObjectEditorCheck 111. **Spend:** API $1.07 of $4.00.
- **0.17.22** — **The Kingdom of Horror has an object kit, and its first map is edited again from it** (2026-12-09; the
  `kh-art` session; the owner on the third round: "这次还可以。虽然和概念图还是有很多偏移，在细节上少了很多，然后也有很多大小非常奇怪，比如那个
  熔岩巨龙，就太扁了，而且这样的地图也没有什么挑战性。但是这不妨碍我们生成assets。我们需要重新设计很多assets，然后重新编辑地图。"). **Painted:** seven
  sheets by GPT Image 2.5 Sunburst, each thing alone and large with a first-round district concept attached
  (`Tools/realm_art/khf_objects_prompts.json`, `KHF-…`, transparent): the Lava Dragon designed again (a dragon's build,
  14.7 × 9 m; painted on 2.5 and on 2.6 from one brief to choose the painter), the Grinning Gate, the Pumpkin Keep, the
  Hollow Giant (eyes shut, its arch open), the Great Lantern, a hanging walkway, and four traps. **Cut:**
  `Tools/realm_art/kh_objects.py` (the Vanilla Kingdom's cutter with this realm's rules) makes **105 object kinds** in
  `Assets/Objects/KingdomOfHorror/` from those and from the first round's 27 free sheets, each sized against a 2 m
  fighter and measured: 5 subjects, 9 roads and traps, 31 castle, 35 wood, 25 mire; `kh.catalogue.json` files them in
  the editor's library beside the obstacles. Walls are the only solids; the walkway, the cage and the lantern hang from
  a top pivot and swing; the rotten bridge and the lily pads give way; the toadstool springs; spikes, bramble, brazier
  and cauldron hurt. `objectkit` turns a sidecar's free pendulum into the engine's. **A map:** H1 The Hollow Yard edited
  again, "Cross the lava or ride the dragon" (`Tools/realm_maps/build_kh_redo.py` →
  `Maps/Drafts/kh_hollow_yard_redo.json`, 64 × 36 m, 65 objects): the dragon on a broken wall-walk pours the lava fall;
  the high road crosses spikes, a bridge that gives way, the dragon's back and a swinging cage; the low road hops a
  column in the lava, cuts the gate's vine and crosses a rotten bridge; the backdrop is the sky and its moon alone. A
  draft: `Maps/Drafts/` is read by nothing, so the pool and its checks are untouched. `KhMapShots` takes
  `--map=ID:bottomH:x:h`. **Docs:** `kh-art.md` §7 and tables, both KH GDDs, HANDOFF §0, three KNOWLEDGE caveats.
  `ColliderTags.Known` learnt `spikes` and `thorn` (the content check refused 25 colliders whose tags it did not know:
  the kit now uses the game's words). **Checks:** build 0 warnings 0 errors; ObjectEditorCheck 111; MapContentCheck
  5559 (548 tile kinds); KhMapsCheck 3178; DictionaryCheck 2357; ObstacleCheck 304; RunWalkCheck 2142 (7 worlds).
  **Spend:** $0.51 (API $0.95 of $4.00). **Open, the owner's:** their word on the pilot map.
- **0.17.21** — **The Kingdom of Horror's concepts are painted a third time, in the settled look** (2026-12-09; the `kh-art`
  session; the owner on the v0.17.19 concepts: "我感觉这个两种艺术风格有点不搭边呀。你在画新的概念图的时候有没有把之前的喂进去？那是我们
  讨论过的，确定的艺术风格，但是似乎并没有严肃执行。"). The finding: no. `KHD-KH-REALM-A` was painted from text alone (`"refs": []` in
  the ledger), its composition words asked for flat paint ("big flat shapes of colour", "low contrast and little
  detail"), and every other picture of that round, the plants' stage sheets included, was painted from it. The settled
  look is two pictures, `HC-C` and the witch-green key B full size (`KHC-KH-REALM-B`); neither had been attached.
  **Done:** each of the six concepts painted again as `KHE-KH-{REALM,L1,S1,H1,X1,B1}-A` with those two pictures
  attached: the `KHD` picture gives the composition and its one main subject, the settled pictures give the paint
  (thick impasto, deep darks, saturated glow, painted texture on every surface). Made in the ChatGPT desktop app on
  the owner's subscription, as they asked ("你开一个astra模型（thinking median）让它重新画"; "you should open chatgpt instead of
  codex. I already opened it."): Chat mode, GPT-6.2 (the Chat picker shows no "Astra"), thinking effort Medium, one
  conversation, three pictures a message, 1672 × 941 each, no dollars; the app was driven by computer use with the
  owner's yes to full-screen control. `Tools/realm_art/khe_concept_prompts.json` holds the six messages as sent.
  **New:** `openai_image.py file RECIPE ID=PICTURE.png … --made-by … --source …` files a picture made outside the API
  like one made through it (original, preview, manifest row, the realm's page), free; `file_picture` takes a maker
  and a source from the job. **Docs:** `kh-art.md` §6 (the finding, the round, what follows, how the app was driven)
  and its tables; `Docs/Art/OpenAIImages.md` §8 (pictures made in the ChatGPT app); `RealmRepaintPipeline.md` §10 and
  two KNOWLEDGE caveats (a settled look is fed in as pictures, not words; what is painted from an anchor inherits its
  look); `KingdomOfHorror.gdd` status, §10.3 and its decisions log; HANDOFF §0. **Open, the owner's:** their word on
  this look. After a yes: the vine's and the tree's stage sheets and four Rika clips again from `KHE-KH-REALM-A` (their
  art in the game is still the flat round's), then the objects and the maps. No game code or data changed: checks not
  re-run. Spend unchanged: $0.44 of $4.00, Rika 1030.
- **0.17.20** — **The haunted vine and the haunted tree are painted in the game** (2026-12-09; the `kh-art` session; the
  owner: "每种东西都要有三个阶段… 然后可以apply到地图中"). Both were shapes drawn by code (a green bar with pink triangles, a
  brown rectangle under a purple blob). Now `Scripts/Obstacles/ObstacleArt.cs` reads each plant's three stills and its
  growth sheet with their measures, and `HauntedVine` and `HauntedTree` draw from them: a still at rest (the sprout, the
  grown vine; the tree's stump asleep, the full tree), and while it grows the frame whose height matches the body's
  length. A vine's picture is sized by how far its growth can reach (`HauntedObstacle.ReachPx`), turned for its direction,
  slimmed or widened toward its thickness, and drawn as two stems when the body is very thick (the gate's vine). A flash
  brightens the picture instead of laying a rectangle over it. **Fixed on the way:** in play every vine stood in front
  of a flat yellow box, its kind's greybox shape; a kind that draws itself no longer shows it
  (`MapObjectArt.DrawsItself`). The dictionary's two entries have their pictures. Nothing a body does changed. Checks:
  build 0/0; ObstacleCheck 304; KhMapsCheck 3178; MapContentCheck 5450 (548 tile kinds); ObjectEditorCheck 111;
  RunWalkCheck 2142 (7 worlds); BossFightCheck 500 (13 bosses); DictionaryCheck 49 entries, 2357 checks; FeedbackCheck
  248; each headless, one at a time, under a scratch HOME. Pictures: `Docs/_handoff/kh-art/ingame/`. Caveats:
  `KNOWLEDGE.md`.
- **0.17.19** — **The Kingdom of Horror's concepts are painted again, each with one main subject; the haunted vine and
  tree have three growth stages and Rika's growth between them** (2026-12-09; the `kh-art` session; pictures and tools, no
  game change yet). The owner chose the painter ("就用image2.6吧"), let Rika run as a test, set the redo's limit at $4 and
  left each map's subject to the session ("一定要有主体"). **Concepts** (GPT Image 2.6 Sunburst,
  `Tools/realm_art/khd_concept_prompts.json`, ids `KHD-…`): the realm's key concept in two takes (the Hollow Castle alone on
  its crag, its keep a giant jack-o'-lantern, the moon behind it) and one per map: the Hollow Giant (L1), the Great
  Lantern (S1), the Lava Dragon (H1), the Grinning Gate (X1), the Pumpkin Keep close (B1). The brief names one subject and
  says what stays empty; 2.6 kept it on every first roll. **The obstacles**: one sheet per plant with its three stages at
  one scale (`khd_obstacles_prompts.json`), cut onto one canvas with one root point (`Tools/realm_art/khd_stages.py`: the
  stills in `Assets/Sprites/Obstacles/`), and four Rika clips, 32 frames each, joining stage 1 to 2 and 2 to 3
  (`Tools/rika/jobs/hauntedvine.json`, `hauntedtree.json`). `Tools/realm_art/khd_growth.py` keeps the frames that grow
  (Rika overshot one clip to twice its end picture and sank back), grades each to the stills, mends the keyed rim and
  writes one growth sheet per plant with each frame's height. The game still draws both by code. Spent: $0.44 of the $4
  and 32 Rika credits. `Docs/_handoff/kh-art.md` §2 and §4; `Docs/Art/RikaAnimation.md` §12.
- **0.17.18** — **The Kingdom of Horror's art is reviewed against the Vanilla Kingdom's method** (2026-12-09; the `kh-art`
  session, Fable; documents and pictures, no game change). The owner looked at the dressed maps and called them very
  ugly: the method was not followed, the backgrounds repeat castles and have no main subject. The review agrees and counts
  it: the Vanilla Kingdom's maps hold 5 to 24 painted objects with their own colliders each and lay no backdrop piece
  twice; the Kingdom's five hold none (every painting is a Decoration tile over grey shapes) and lay each far band 3 to 5
  times; its concepts were never put to the owner and name no subject. The record, the four side-by-side pictures and the
  concept bake-off's brief and prices: `Docs/_handoff/kh-art.md`, `Tools/realm_art/kh_bakeoff_prompts.json`. Nothing
  spent; the bake-off waits for the owner's word on models and money.
- **0.17.17** — **All 25 checks green on the dressed build** (2026-12-04; a record, no game change). v0.17.16 built with
  0 warnings and 0 errors and passed every check, run one after another: MapContentCheck 5450, KhMapsCheck 3178,
  RunWalkCheck 2142, TestingCheck 90, BalanceCheck 193, DictionaryCheck 49 entries, CleopastarCheck 68, HudCheck 35,
  MainPageCheck clean, PixolotlAnimCheck 264, PixolotlKitCheck 75, PomeCheck 27, SaveBookCheck 116, AudioCheck 1236,
  FeedbackCheck 248, VfxCheck 1851, ColliderStudioCheck 27, ObjectEditorCheck 111, FlowCheck 100, RealmCheck 44,
  RecruitShelterCheck 419, Zone6Check 115, ObstacleCheck 304, SoulCheck 72, BossFightCheck 500. `HANDOFF.md` §0 holds the
  list and what is next (the obstacles' sprites; retiring the old maps on the owner's word).
- **0.17.16** — **The Kingdom of Horror's five maps wear their painted kit** (2026-12-04; the `kh-kit` session's Part 2,
  Opus 5.5, branch `claude/kh-kit-922e9f`; the owner: "Also apply the art assets to the map"). **The Hollow Yard** (the
  Castle's kit), **The Drowned Path** (the Mire's), **The Hanging Wood** (the Wood's), **PumpKing's Castle** (the Wood's
  up the climb, the Castle's above) and **From Mire to Gate** (all three, by where the player stands) are dressed by
  `dress()` in `Tools/realm_maps/build_kh_maps.py` and `_castle_dress` in `build_maps.py`, with `kh_dress.py`: sky, far
  and middle behind the fight, painted ground swapped in cell for cell, limbs, planks, balconies and bridge sections
  drawn over the greybox one-ways, walls and towers built from the wall block and its six variants, lava and swamp
  water, a foreground. No collider, obstacle, marker or Vine Zone cell moved (`KhMapsCheck`, unedited). The kit also
  took the lead's three changes (a low cap lifts its own moss instead of a ruled line; the lava fall is a ragged stream
  from a dragon spout with a splash; the Mire's water reaches back behind its banks) and the seventeen fine-grained
  sheets, all cut as variants. **One realm, its districts' sets, by data:** the Castle's kit lives in the castle
  district's set (`hc`, medium "HC"), the Mire's, the Wood's and the sky in the Hollow's (`kh`); `TileSets.Info.Realm`
  lets one realm's sets share a map; `RunWalkCheck`'s "castle map" is a realm in the castle's medium (the red line of
  v0.17.14 is green). PumpKing's fight now plays the Hollow Castle's theme, since most of its cells are the castle's.
  The vines, trees, pumpkins and souls are still the shapes code draws. Pictures `Docs/_handoff/kh-kit/dressed/`; four
  caveats in `KNOWLEDGE.md`. The six old maps and the two code-painted kits are still in the game.
- **0.17.15** — **The second round's records** (2026-12-04; documents only). `HANDOFF.md` §0 and the lead's hand-off file
  (§8) say what landed (v0.17.12 the merge and the naming scheme, v0.17.13 the greyboxes, v0.17.14 the kit), what the
  `kh-kit` session was told for its Part 2 (dress the five maps, one commit per map; three changes to the kit; the
  seventeen new sheets as variants; its four sets one realm by data), and the sprites follow-up for `kh-vines`, written
  and not yet sent. The 25 checks on the joined build: 24 green, and `RunWalkCheck` red on one line until The Hollow Yard
  is dressed (a high-ground map must be a castle map). `PixolotlAnimCheck` is a timing check: it failed once under load
  and passes alone.
- **0.17.14** — **The Kingdom of Horror's kit, cut from its paintings** (2026-12-04; the `kh-kit` session, Opus 5.5, branch
  `claude/kh-kit-922e9f`, its Part 1). **`Tools/realm_art/kh_kit.py`** cuts the twenty-four kept pictures into the kit:
  the shared sky with its moon lifted out (each district hangs it where its concept does); per district a backdrop set
  (far 0.06, middle 0.25, near, foreground 1.2); ground strip atlases (`ground.khc_walk`, `khc_rock`, `khm_bank`,
  `khw_path`: a moss cap over a body); 23 one-way platforms, with a limb and a plank walk that join to any length; the
  castle's wall block (4 × 4 m, seamless), battlement, gateway, tower, cone roof, hoarding, windows, torches, banners,
  spout and cauldron; lava, a lava fall and swamp water with the game's live water effects. Ids `khc` (Castle), `khm`
  (Mire), `khw` (Wood), `khs` (sky); the old `kh` and `hc` sets are untouched. It prints the law on every run: the key
  keeps all crimson and violet, hot pink in scenery is repainted, every cap is lighter than its body. **Three kit maps**
  (`Maps/Dev/kh_kit_castle.json`, `_mire`, `_wood`; dev maps, dealt nowhere) rebuild each concept's opening screen, and
  `Tools/realm_maps/kh_dress.py` lays the kit on any metre-mode map. Pictures `Docs/_handoff/kh-kit/` (each opening
  screen beside its concept); hand-off `Docs/_handoff/kh-kit.md`; ten caveats in `KNOWLEDGE.md`. Not yet on a played map:
  the five maps are dressed next.
- **0.17.13** — **The Kingdom of Horror's four new maps, as greyboxes** (2026-12-04; the `kh-greybox` session, Opus 5.5,
  branch `claude/kh-greybox-a8c61f`). **The Drowned Path** (low ground, 64 × 26 m), **The Hanging Wood** (sea level,
  68 × 30 m), **The Hollow Yard** (high ground, 60 × 34 m) and **From Mire to Gate** (the showcase, 72 × 40 m):
  `Maps/kh_*.json`, built by `Tools/realm_maps/build_kh_maps.py` (one geometry function per map, an empty dressing
  step), dealt in the Kingdom of Horror by their band and listed in Testing. Shapes only: ground, one-way limbs and
  planks, wading water, lava, Vine Zones, vines and haunted trees placed by hand, soul nests in the air. Each has a low
  road that cannot be passed without cutting and a high road that can. **`KhMapsCheck`** (new, 3179 checks) measures
  every protagonist's jump (8.27 m) and run in real physics, then proves on each map that every goal is reached with one
  jump by all five, also under eight seeds of dealt vines. What moved from the design (`KingdomOfHorrorMaps.gdd` §3.1):
  gates and trees stand 9 m, trees on a 1 m mound; limbs that cross them a metre higher; The Hollow Yard's towers are the
  gatehouse as built (15 m, a passage through each foot, the wall-walk at 15 m); Vine Zones stop a metre under the high
  road. Pictures `Docs/_handoff/kh-greybox/`; hand-off `Docs/_handoff/kh-greybox.md`; seven caveats in `KNOWLEDGE.md`.
- **0.17.12** — **The two horror worlds are one, and its names are standardised** (2026-12-04; the `kh-merge` session,
  Opus 5.5, branch `claude/kh-merge-850228`). **HollowCastle retires into the Kingdom of Horror**: `WorldDef.Pool` holds
  seven worlds; `WorldDef.Retired` keeps `HC` (name, colour, page art) with `MergedInto = "KH"`, so a save made on the
  pool of eight wakes node for node, its HC fights dealt the Kingdom's maps by altitude, PumpKing standing in, nobody
  recruited (`WorldDef.InPool` for new runs, `DealtAs` for map dealing). The `hc` tile set is the Kingdom's **castle
  district**, dealt on high ground only, as Cloud Court is for the Palace; a castle fight plays the Hollow Castle's theme
  and effects through the set's new `Medium`, while the wood keeps the waltz; the castle spawns the world's crab 50 ·
  soul 50. Maps: `horror_high_ground`, `dungeon_sea_level`, `dungeon_low_ground`, `dungeon_boss_arena` deleted through
  their builders; `dungeon_high_ground` and `dungeon_hollow_gaol` are the Kingdom's high ground; `horror_hanging_wood` is
  sea level. One dictionary realm entry; the docs that named eight worlds rewritten. **The naming scheme** (the owner, in
  that session: "Sure standardize the naming scheme and don't need to implement other realms yet"):
  `KingdomOfHorror.gdd` §2.1 — the world is the Kingdom of Horror, every fight there is labelled Hollow Castle, its
  districts are the Mire and the Wood (together the Hollow), the Castle and PumpKing's Castle; the sets read "Hollow
  Castle: the Hollow" and "Hollow Castle: the Castle"; the six old maps "Hollow Castle · …"; ids and files never move.
  **Seventeen fine-grained piece sheets** (the owner: "If we have credits try to fine grainedly generate other assets"),
  painted by that session through the API for $0.86 ($2.12 of the $5 spent, $2.88 left): tree, stone, grave, reed, plant,
  stump and lantern variants, six wall blocks, windows, hangings, the spout and cauldron, a bridge section, the keep
  (`KingdomOfHorrorMaps.gdd` §4.3, recipe `Tools/realm_art/kh_pieces_prompts.json`). Hand-off `Docs/_handoff/kh-merge.md`;
  three caveats in `KNOWLEDGE.md`. Its checks at landing: RunWalkCheck 2118 (seven worlds, a save on the pool of eight
  woken and played), MapContentCheck 4036, DictionaryCheck 49 entries, the rest unchanged.
- **0.17.11** — **The Kingdom of Horror's kit is painted** (2026-12-04; pictures and documents, no game change). On the
  owner's "Let's do it. Also apply the art assets to the map" the three district concepts were separated one run per
  layer in their own frame (`Docs/Art/RealmRepaintPipeline.md` §10): a shared sky plate; far, middle, near, walk and
  foreground for the Castle, the Mire and the Wood; and eight free sheets (castle pieces, ground slabs, liquids,
  platforms, scenery, the vine's parts, the haunted tree in four states, the pumpkin from unripe to smashed).
  Twenty-five pictures, twenty-four kept: seven on Tripo's last 140 credits, eighteen through OpenAI's API for $1.26 of
  the owner's $5. Recipe `Tools/realm_art/kh_layers_prompts.json`; previews under
  `Docs/Art/Realms/KingdomOfHorror/layers/` and `components/`; the list and what was learnt in
  `Docs/KingdomOfHorrorMaps.gdd` §4.2 (a ripe obstacle pumpkin's face is hot pink, the danger colour; hot-pink sprigs in
  scenery sheets are repainted by the cutter; a forest's far layer must have its sky named as taken away). The soul's
  pose sheet was refused by OpenAI's moderation and is not painted. Running beside it, unlanded: the world merge and the
  four greyboxes (Opus sessions `kh-merge`, `kh-greybox`).
- **0.17.10** — **The Kingdom of Horror's map pool, and how its art is applied** (2026-12-04; a document, no game
  change). v0.17.1–v0.17.9 were landed on `main` and pushed on the owner's "Push". Their question — "how about the art
  assets of those maps? Are we applying the art concepts to follow our design rule for maps?" — is answered by the new
  **`Docs/KingdomOfHorrorMaps.gdd`**: the Vanilla Kingdom's rules and order (design, greybox and play, paint the kit from
  the concepts, dress, accept, retire); the realm's own rules (two roads in every map: vines close the low one, souls
  haunt the high one; magenta for danger only; a wall is hopped at 6 m or less, or not at 12 m or more); five maps with
  coordinates (The Drowned Path, The Hanging Wood, The Hollow Yard, From Mire to Gate, PumpKing's Castle); and the
  pictures the kit needs, with which key colour each takes. The three district concepts are recorded as kept.
- **0.17.9** — **The soul, the Kingdom of Horror's foe, and the spawner's third kind** (2026-12-04): the `kh-souls`
  session's branch `claude/kh-souls-50f6c6` (Opus, six unversioned commits) merged on top of the obstacles. Built from
  `Docs/KingdomOfHorror.gdd` §4 and §7.1 as a plain shape drawn by code:
  - **`SoulFoe`** (`Scripts/Foes/`): no gravity and no terrain (ground, walls, platforms, soft volumes, hazards and
    vines do not stop or hurt it); it wanders within 8 m of where it spawned; its **haunt** deals its ATK (15), stuns 1 s
    and uses it up with no kill; it **chases** a player in its scope at 9 m/s from level 2 (8 m; 12 m from level 3);
    **Last Breath** from level 4 (a blast 0.5 s after it is destroyed: 3 m, 30, the stun) and **Burst** from level 6
    (the same blast next to a player). `BaseFoe` gained small hooks that default to today's behaviour (`UseUp`,
    `FeelsTheMap`, `AggroUnlocked`, `SpeedShare`).
  - **The spawner's third kind:** a map's foe table may name a soul weight; a map that names none takes its world's row
    in the new `Data/Balance/Shared/FoeMix.json` (the Kingdom of Horror: crab 50, seagull 0, soul 50). No map on disk
    changed, and a mix with no souls draws exactly as before. Slaughter owes a wave one more foe for a soul that was
    used up.
  - Numbers in `Data/Balance/Foes/Soul.json`; the dictionary lists the soul (50 entries); effects and sound rows for the
    haunt, the swell and the two blasts; new check `res://Scenes/Foes/SoulCheck.tscn` (72 checks).
  - The lead's part: `sight.fromLevel` stands as the soul's own number (T60 §3 words the exception); the painted gate
    behind the castle's open passage is gone (it read as shut doors; `build_maps.py`); three caveats in `KNOWLEDGE.md`;
    the GDD's as-built notes (§4.1); `CLAUDE.md` and `40-QA.md` name the soul check. Hand-off and pictures:
    `Docs/_handoff/kh-souls.md`, `Docs/_handoff/kh-souls/`.
  - **All 24 checks pass on the joined build** (SoulCheck 72, ObstacleCheck 304, BalanceCheck 193 on 27 files,
    DictionaryCheck 2391 with 0 errors and 0 warnings, BossFightCheck 492, RunWalkCheck 2163, MapContentCheck 4109, and
    the rest as before).
- **0.17.8** — **The Kingdom of Horror's obstacles: the haunted vine, the haunted tree, the Vine Zone, the castle's
  gatehouse** (2026-12-04): the `kh-vines` session's branch `claude/kh-vines-fa33e3` (Opus, eight unversioned commits)
  merged. Built from `Docs/KingdomOfHorror.gdd` §5–§8 as plain shapes drawn by code:
  - **The obstacle** (`Scripts/Obstacles/`): a combat target on the Foe side that is not a foe (no kill count, no drop,
    outside the cap). A vine grows from a sprout at its own speed, up, down or sideways, until rock or its length; it
    is solid to bodies and shots; its touch deals 15, shoves 8 m/s and stuns 0.3 s; cut down, it rests 8 s and grows
    again. A haunted tree stands from the start (180 health, 20 s). Both take the fight's foe level, evolve after 25 s,
    grow the Black Prison's pumpkin from level 4 and throw it at the player from level 6. `PrisonPumpkin` is shared,
    not copied; PumpKing's ultimate is unchanged.
  - **Numbers** in `Data/Balance/Obstacles/` (a new kind); the dictionary lists the vine and the tree (49 entries).
  - **On the map:** two kinds in the editor's library with their settings behind ⚙, and the Vine Zone
    (`rule.kh_vineZone`), dealt in a fight from the node's stream.
  - **PumpKing's castle** (`Maps/horror_pumpkings_castle.json`, rebuilt by its builder, now format 4): the front tower is
    a gatehouse 15 m high with a passage through its foot, the gate's vine in it, hoardings at 5 m and 10 m inside, his
    low perch on its top, and a slow vine on the second terrace. **His reach moved:** the tall tower now reaches only the
    gatehouse's top; the climb is reached from the gatehouse (BossFightCheck's castle stage measures it from his aim).
  - New check `res://Scenes/Obstacles/ObstacleCheck.tscn` (304 checks) and a picture tool, `ObstacleShots`. Five caveats
    in `KNOWLEDGE.md`; the session's hand-off and pictures are `Docs/_handoff/kh-vines.md` and `Docs/_handoff/kh-vines/`.
  - Open, for the owner: a random pumpkin lands within about 2.6 m of its vine at the Black Prison's speeds; the boss's
    new reach.
- **0.17.7** — **The Kingdom of Horror: key B, the realm painted full size, a concept for each district** (2026-12-04;
  no game change). The owner picked the witch-green key ("b"): a green-tinged moon in a violet sky, sea-green mist over
  the low ground (`KingdomOfHorror.gdd` §10.1 and §13). Painted from it by GPT Image 2.5 on Tripo, four pictures, 80
  credits: `KHC-KH-REALM-B`, the whole kingdom full size from the picked panel, the anchor; and from that anchor
  `KHC-KH-MIRE-A` (low ground: water to wade in, a vine across the path), `KHC-KH-WOOD-A` (sea level: a haunted tree in
  the path, pumpkins in its branches) and `KHC-KH-CASTLE-A` (high ground: the lava fall, the cauldron, a bridge over
  lava). Filed in `Docs/Art/Realms/KingdomOfHorror/concept/`; prompts in `Tools/realm_art/kh_concept_prompts.json`.
  They wait for the owner's approval before any layer is cut.
- **0.17.6** — **The Kingdom of Horror: the build started, the first concept sheet** (2026-12-04; no game change).
  Two Opus sessions build from `Docs/KingdomOfHorror.gdd`, as the owner asked ("let opus do the coding part", "Yes, side by
  side"): `kh-vines` (the vine, the tree, the shared pumpkin, the Vine Zone, the castle's 15 m gatehouse) and `kh-souls`
  (the soul and the spawner's third kind); the merge of the two worlds waits for them. The art: the recipe
  `Tools/realm_art/kh_concept_prompts.json` and the first sheet `KHC-KH-KEYS-A` — one composition of the realm in four
  colour keys (blue hour, witch green, violet dusk, teal marsh), painted from the owner's pick HC-C by GPT Image 2.5 on
  Tripo (20 credits) and filed in `Docs/Art/Realms/KingdomOfHorror/`. The owner picks the key next. `HANDOFF.md` §0 and
  `Docs/_handoff/lead/v017_horror_castle.md` §4–§5 say who runs what.
- **0.17.5** — **The Kingdom of Horror designed from the owner's answers** (2026-12-04; documents only). All sixteen
  answers are in (`Docs/KingdomOfHorror.gdd` §13 has them word for word). The new realm GDD, **`Docs/KingdomOfHorror.gdd`**:
  one world from two (the Kingdom of Horror keeps its name, HollowCastle retires, seven worlds; the swamp and the wood on
  low ground and sea level, the castle on high ground; saved runs keep working); levels as the Vanilla Kingdom's foes
  ("Please refer to VK foes design"); the **soul**, a foe spawned like other foes, whose haunt deals damage, stuns 1 s
  and uses it up, which chases at 9 m/s from level 2, bursts when destroyed from level 4 and next to a player from
  level 6; the **haunted vine and tree**, obstacles and not foes, which grow at their own speed, block, strike on
  touch, grow back 8 s after being cut, and from level 4 grow the Black Prison's pumpkins, thrown at the player from
  level 6; **PumpKing's castle**: the front tower becomes a gatehouse 15 m high ("15m. After that is a platform so the
  player can also jump back"), a vine in its gate, hoardings on its inner face; the art lock and the plan; the build
  order. `FOES.gdd` §4a and `MapGDD.md` §2 point to it. Nothing is built.
- **0.17.4** — **The horror castle: the boss map checked as the starting reference** (2026-12-04; documents only). The
  owner: "我们后来又在map editor里面更新了boss fight请检查那个地图并当作起始参考". Checked: `Maps/horror_pumpkings_castle.json` as
  rebuilt on 2026-12-03 (v0.15 round 2) is the newest boss map anywhere — the same file in every checkout and on GitHub,
  and the in-game editor's save folder (`user://maps_1m`) holds no castle. Measured in the file and recorded in
  `Docs/_handoff/lead/v017_horror_castle.md` §2a: 120 × 84 m; a 24 m strip of wood; four terraces, 24 m up; a 62 m
  bailey; a 6 m front tower with his low perch; a 28 m tall tower with his high perch; the gate and the curtain wall
  are paint behind the fighters, so nothing blocks the way in. The wall question now starts from it: the front tower
  becomes the gatehouse, with a vine-filled passage through its foot. The decisions page (version 2, sixteen questions)
  shows the map as saved and the change marked on it (`Docs/_handoff/lead/horror_castle/`), and asks the owner to confirm
  it is the map they mean.
- **0.17.3** — **The horror castle: the owner's brief and the questions put to them** (2026-12-04; documents only, no
  game change). The owner's second v0.17 brief: HollowCastle and the Kingdom of Horror become one realm in the colourful
  gouache look, its feature is obstacles (vines and haunted trees that grow and block, souls that fly through everything
  and stun), and PumpKing's castle gets a wall too high to jump with vines in its gate. They asked to discuss before
  anything is made, so nothing is designed or built: `Docs/_handoff/lead/v017_horror_castle.md` holds the brief word for
  word, what the game has today (the two kits and their ten maps, the level gates, who can cross a wall, the walking
  speeds, the picture budgets) and the fifteen questions with the lead's picks;
  `Docs/_handoff/lead/v017_horror_decisions.html` is the page they answer on
  (https://claude.ai/artifact/DrRvGnsdd3Wkr8Kzh2cuBk, ids `hc-*`). `HANDOFF.md` §0 opens with it.
- **0.17.2** — **The dictionary's law, its pictures, the enemy lore cut and the boss crab** (2026-12-04): the `dictionary`
  session's branch `claude/v016-dictionary-6da165` (four unversioned commits) merged. The dictionary's half of the
  owner's v0.16 answers:
  - **One law for every file** (v16-fields: "standardize the dict, so in the future every file follow the same law"):
    a template per kind and one for abilities in `Data/Dictionary/_Templates/`, each listing every key in one order
    with the value that means "not written yet". All 46 entries were rewritten to them. `DictionaryLaw` makes
    DictionaryCheck refuse a missing, extra or out-of-order key, a wrong type, or a file not in canonical form.
    `Tools/dictionary/dictionary.py new|format|check`; `Dictionary.gdd` §2 is the law.
  - **Pictures** (v16-look: "Now since we have the sprite and skill label, we can put them into the dictionary now"):
    `art` is `picture` and `icon` for every kind. A page opens with its picture, and the lists show icons. Filled
    where the repo has art: posters and mugshots, Boss PumpKing, the Ferryman, the Asura, the crabs, the gull,
    12 items and six realms' save-book pages. An empty text reads "not written yet".
  - **The enemy lore cut** (v16-lore: "No need to add those. I haven't decide those enemies yet"): the invented images
    in seven zone-6 bosses' summaries and fourteen one-line move readings (every line listed in
    `Docs/_handoff/dictionary.md`). The items' summaries and PumpKing's lore are kept, the lead's reading.
  - **The boss crab under foes** (v16-bosscrab: "You make the decision"): `foe/boss_crab`, so 47 entries.
  - **Wu Lin:** the Banboo Maze's other names are Wulin (武林) and Wu Lin; a page names a referenced entry's other
    names. CLAUDE.md's numbers convention now points at the templates.
  Checks, all 22: build 0/0; the law holds (47 files); DictionaryCheck 2173, 0 errors, 0 warnings; HudCheck 35;
  BalanceCheck 169; MainPageCheck clean; BossFightCheck 492; MapContentCheck 4102; RunWalkCheck 2163; TestingCheck 90;
  the rest unchanged.
- **0.17.1** — **The owner's answers to the v0.16 review page: the design docs follow the game** (2026-12-04).
  16 of the 17 `v16-*` decisions are answered; `v16-offering` has no answer, so the Offering stays. The seven places
  where a GDD and the game disagreed are settled in the docs:
  - Pomegraknight walks 10 m/s (`Pomegraknight.gdd`).
  - The homes are the game's: Cleopastar in Starland, Pixolotl in The Forgotten, Sifu Pangda in Banboo Maze · Wulin
    ("Sifu in Wu Lin"). Their GDDs, `NODES.gdd`, `MapGDD.md`, `Feedback.gdd`, `VFX.gdd` and `Audio.gdd` say so, and the
    TBD registry's #19 (the realm half), #24, #37, #38 and #48 are resolved.
  - The Forgotten Kashaya's passive is the game's extra 50 %, not thorns (`ITEMS.gdd` §7.10); the Weird Mushroom's (f)
    rolls as (e) (§7.13).
  - The seagull's poop works from level 1 (`FOES.gdd` §2).
  - Māra's Hand of the Wheel never comes in the Humans' or the Gods' realm (`Mara.gdd` §6), and his Offering stays (§7.5).
  The dictionary's part of the answers (one law for every entry, its pictures, the enemy lore cut, the boss crab) is
  with the `dictionary` session. No code changed.
- **0.17.0** — **v0.16 closed** (2026-12-04; the owner: "After changing everything, turn to ver 0.17"). `HANDOFF.md` §0
  rewritten as "Start here — v0.17.0": what the v0.17 brief changed, the decisions taken where it left room, where the
  work is (not pushed), what is open; the v0.15–v0.16 line moved to §0a, v0.14 to §0b, v0.13 to §0c. Every check green
  on v0.16.11 (listed in §0).
- **0.16.11** — **The owner's v0.17 brief: the UI bugs, and everything working well** (2026-12-04).
  - **The map editor** (`Docs/MapObjects.gdd` §10a): no Move icon — Objects moves objects and takes V, and a drag that
    starts on the tile selection moves it with the select tools; icon names after 1 s (was 2 s); ONE library in every
    mode — the Tiles palette is gone (`PalettePanel.cs` deleted), a terrain tool turns the library to ▦ Tiles with the
    realm's rule zones first, a tile kind's click gives it to the brush; a ⚙ on every library tile — an object kind's
    collider studio, a tile kind's effect area; a tile kind's new collision reaches its copies placed as objects
    (`ObjectKindRegistry.InvalidateAdapters`, never called until now); the Eraser and the Eyedropper act on objects.
  - **Rule zones deal clouds in every fight** (`Docs/MapCreation.gdd` §6): `RuleResolver.ForPlay` in the arena (the
    node's own stream) and the Playtest; a spawn table may name object kinds; the Cloud Zone deals the VK cloud objects;
    zones in the sky of all fourteen VK maps (`build_vk_maps.cloud_zones`) and the Cloud Court's corners
    (`rule.pl_cloudZone`); objects keep clouds out of their art. `MapScreenshot -- --deal=<seeds>` pictures them.
  - **Only walls block** (`objectkit.py walls-only`, 26 VK kinds): buildings with roofs, plants, pots, props, rims and
    plinths keep a one-way top and let you walk through; stone walls, shore rocks and the breakwater stay solid.
  - **The fountains bounce** like the awning stall's roof (12 m); a springboard that names its collider bounces from it
    only (`MapBehaviourContext.Shapes`) — the stall's counter no longer throws.
  - **The HUD's skill slots** (`Hud.cs`, `SkillLabels.cs`): each protagonist's own skill labels on Shift and E, on a
    light badge under the key, the cooldown's seconds large and outlined; the generic E icon drawn in shapes (its SVG
    letter was never drawn). Ten labels, black/greys/transparency only (`Tools/skill_labels/make_labels.py`), named in
    the dictionary (`labels`, `Docs/Dictionary.gdd` §3) and checked by DictionaryCheck and the new `HudCheck`.
  - Checks: the content check deals every map's zones and probes walls and fountains; the editor check 108; HudCheck 35.
- **0.16.10** — **v0.16 for the owner's review** (2026-12-03). The review page is published at
  https://claude.ai/artifact/7gdC2ri7dyLX6gsZ3DVs1L (source `Docs/_handoff/lead/v016_review_page.html`, with the dictionary
  export beside it). It holds the data structure, the whole dictionary to browse, and 17 decisions.
  - **On v0.16.9, every check green:** BalanceCheck 169 checks over 23 files; DictionaryCheck 1967 checks, 0 errors and
    0 warnings; BossFightCheck 492; RunWalkCheck 2163; and the other fifteen.
  - `BossPumpKingNumbers.cs.uid` committed. `HANDOFF.md` §0 rewritten for v0.16.
- **0.16.9** — **Boss PumpKing's numbers in his file (step 2)** (2026-12-03). Merged `claude/v015-pumpking-9cad91` (`89f6dd3`):
  - `Bosses/PumpKing.json` is `basedOn: "Protagonists/PumpKing"`, with the owner's patch: `ba` {`heads` 3, `spreadDeg` 20}
    and `skill1` {`cooldownSec` 10}, each with the owner's words in its `_note`.
  - It also holds his `magazine`, his `boss` block, and `brain`: 13 thresholds plus `ruleCooldowns`, which were literals
    in `BuildRules`.
  - `BossPumpKingNumbers : PumpKingNumbers`; `BossPumpKing` overrides `NumbersPath` and `ReadNumbers`.
  - The kit's cooldowns are the file's times a `KitCooldownScale` (the row's `boss.cooldownScale`), and the boss's
    class overrides of numbers are gone.
  - The protagonist's file gains `ba.heads` 1 and `ba.spreadDeg` 0.
  - **Proof:** NumbersProbe identical, plus one line for the brain's rule timings.
  - The dictionary's last pending warning is flipped (`PendingSectionsFor` is empty): every boss ability's numbers now
    resolve.
  - **Open:** the head's collision circle (`PumpKingHead.tscn`, 44 px) is a hitbox, so it is balance by T60 §1;
    `shots.head.radiusM` is a candidate.
- **0.16.8** — **The dictionary, final pass: the bosses** (2026-12-03). Merged `claude/v016-dictionary-6da165` (`869ffac`):
  - A boss's missing numbers fail the check. The one exception is Boss PumpKing's kit sections
    (`DictionaryCheck.PendingSectionsFor`), until the `pumpking` session's step 2 lands.
  - Every boss ability names its real section: the Ferryman's Skiff Ram is `skill3`, Māra's Wheel reads `realms`, and the
    Unwritten's tide has none (it stays in code).
  - 41 placeholders in the boss prose.
  - A unit bug fixed: a `PerSec` key is a rate, so `ultRingPerSec` reads "10 /s", not "10 s".
  - The viewer opens a boss's `boss` block first, so a zone-6 kit's shared 200 HP body is not read as its health, and it
    shows a player's keys only on protagonists.
  - Fresh viewer pictures with real numbers are in `Docs/_handoff/dictionary/`.
  - **For the owner:** `Pomegraknight.gdd` says she walks at 8 m/s, but the game plays 10 m/s and has since before v0.16.
    The boss crab, a fallback fighter, has no entry.
- **0.16.7** — **The dictionary, second pass: its numbers through the loader** (2026-12-03). Merged
  `claude/v016-dictionary-6da165` (`055bbeb`, phase B):
  - `DictionaryNumbers.BalanceRaw` now calls `Balance.Raw`; the stand-in reader is gone.
  - Missing numbers are errors for protagonists and foes.
  - Every protagonist and foe ability names its real section. Passives with no `passive` section point where their
    numbers live: Pomegranate Shell → `statuses.burning`, Pumpkin Shell → `skill2`, Starlight Charge → `magazine`.
  - 60 `{…}` placeholders in the protagonists' and foes' prose ("on fire for 5 s", "40 % less damage"), all resolving.
  - Pixolotl's entry rewritten to round 3.
  - **Checks:** DictionaryCheck 1910, 0 errors and 13 warnings (the boss files, written by v0.16.6 on the other branch);
    BalanceCheck, TestingCheck and MainPageCheck green.
- **0.16.6** — **The bosses' numbers in their files** (2026-12-03). Merged `claude/v016-data-core-de2c7c` (`0b9edd1`, part 2):
  - **Every `BossTable` row's numbers** are in `Data/Balance/Bosses/*.json` (13): a `boss` block (`baseHp`, `damageScale`,
    `knockbackTaken`, `stunTaken`, `cooldownScale`, `ultRingPerSec`, `ultRingPerDamage`, `decisionSec`) and a `magazine`.
    Rows keep identity and wiring; `BossDef`'s API is unchanged and reads the file.
  - **The three zone-6 kits of their own** have whole files (`: BossFighterNumbers`, `basedOn: "Shared/Fighter"`): Ferryman,
    Asura and Māra. Each has `ba`, `skill1`, `skill2`, the Ferryman's `skill3` Skiff Ram, the Asura's `passive`, Māra's
    `realms`, and a `brain`. Their shots get numbers before `AddChild`. 53 former literals moved, each printed against
    what it replaced.
  - **The nine stand-ins** have files with their own `boss` and `magazine`, played once their own kits exist.
  - **The boss crab:** `Bosses/BossCrab.json`, `basedOn: "Foes/Crab"` (×8 HP, ×2 size, its contact and sight).
  - **Boss PumpKing's file** has its `boss` block and `magazine`; the `pumpking` session adds `basedOn`, the kit patch and
    `brain`.
  - **Stayed in code:** the Wheel of Becoming (a realm table), Māra's strike and image shapes (grey zone, a later `hitbox`
    part), ballistic and ray geometry.
  - **Proof:** NumbersProbe identical (576-line baseline), plus 53 literal lines. BalanceCheck OK (169 checks, 23 files); the
    lint is down to 154 consts and 91 exports.
  - **Checks:** BossFightCheck alone 492, Zone6Check 115, RunWalkCheck 2163, TestingCheck 90.
  - The `.uid` of `PumpKingNumbers.cs`, missed in v0.16.4, is committed here.
- **0.16.5** — **The dictionary, first pass: every identity's entry** (2026-12-03). Merged `claude/v016-dictionary-6da165`
  (`e090b96`); one conflict, `40-QA.md` (both new sections kept). The owner: "complete the 'dictionary' of everything, foes,
  protagonists, items, boss and realms … leave room for labels of protagonists skill".
  - `Docs/Dictionary.gdd` is the feature's GDD (fields, statuses, sources, the voice, the viewer, the check, five open
    questions for the owner).
  - **46 entries** in `Data/Dictionary/`:
    - 5 protagonists, every ability with `labels: []`; Pome Grenade is `prototype`, and Sifu's ultimate and arrival are `planned`;
    - 13 bosses (nine borrow PumpKing's kit for now, and their designed moves are `designed`);
    - 2 foes and 14 items;
    - 12 realms: 8 worlds, the Void Frontier and Avīci, the Black Prison and the Duat.
  - **The reader** `DictionaryBook` (strict JSON, `_` notes), `DictionaryRegistry` (what exists, and `item:`/`realm:` rows as
    trees) and `DictionaryNumbers` (sources, placeholders, units by suffix).
  - **The placeholder viewer** opens from the title's dictionary icon: five tabs, a list, the words, the empty label rows and
    the numbers tree.
  - **`DictionaryCheck`** compares every fact an entry repeats against its registry (colours, icons, home realms, roles,
    domains, owners). `-- --export <dir>` writes the review export.
  - **For the owner:** the lore written beyond the GDDs, and ten GDD/code disagreements, listed in
    `Docs/_handoff/dictionary.md` (Cleopastar's home SL vs PL, Pixolotl's TF, Sifu's BM vs GL, the Kashaya's passive, …).
  - T60 §3's example now puts Boss PumpKing's Shift under `skill1`: Shift is `ControlAction.Skill1`, E is `Skill2`, Q is `Ult`.
  - Phase B still to come: numbers through data-core's `Balance.Raw` instead of its own reader, and missing numbers made
    errors.
- **0.16.4** — **PumpKing's numbers in his file (step 1, the protagonist)** (2026-12-03). Merged `claude/v015-pumpking-9cad91`
  (`5eb4c5b`); two conflicts, `CharacterTable.cs` and `NumbersProbe.cs` (every kit's own part kept):
  - `Data/Balance/Protagonists/PumpKing.json`, read through `PumpKingNumbers` (not sealed: the boss extends it in
    step 2). It holds his kit, the head (bounce, roll, contact, blast, the volley window), Soul Form, and the Black
    Prison's gameplay numbers under `ult`.
  - His folder's lint fell from 43 consts and 18 exports to 24 and 4, every one listed as presentation or engineering
    in `Docs/_handoff/pumpking.md`.
  - **Proof:** NumbersProbe identical (374 lines, the `BossPumpKing` scene's body and magazine included).
  - **Checks:** BalanceCheck, PixolotlAnimCheck (his head probes), RunWalkCheck, TestingCheck, and BossFightCheck run alone
    (492, the volley lines unchanged).
  - **Step 2** (Boss PumpKing's patch and `brain` in `Bosses/PumpKing.json`) waits for data-core part 2.
- **0.16.3** — **Pixolotl's numbers in her file** (2026-12-03, Fable). Merged `claude/v015-pixo-rewind-f62841` (`fbf578b`); two
  conflicts, `CharacterTable.cs` (each kit's own row) and `NumbersProbe.cs` (every kit's lines kept):
  - `PixolotlDef` and `CharacterTable.Pixolotl` became `PixolotlNumbers` and `Data/Balance/Protagonists/Pixolotl.json`, 74 keys.
  - **The sections follow `ControlAction`:** `skill1` is Shift (the reel), `skill2` is E (Sobrecarga), and the tape itself is
    `passive.tape` (both Shift and her ultimate wind it). There are also `passive.float`, `ba` (`liveVolleys`, formerly the
    pool's `× 3`), `ult`, `arrival`, `shots.bubble` and `statuses.trap`.
  - Code with no Pixolotl at hand (the arena starting the tape, the checks) reads `PixolotlNumbers.File`. A bubble keeps
    its caster's numbers.
  - **Lead's rulings (V1–V8): all kept.** Her folder's 14 consts are drawings and array sizes and stay in code. The four
    drawn-only `PixolotlDef` fields stay in the file, one key per old field.
  - **Proof:** NumbersProbe identical.
  - **Checks:** BalanceCheck, PixolotlKitCheck, PixolotlAnimCheck, RunWalkCheck, TestingCheck, and BossFightCheck run alone.
- **0.16.2** — **Cleopastar's numbers in her file** (2026-12-03). Merged `claude/v015-cleo-121153` (`5607b72`); one conflict,
  `NumbersProbe.cs` (both kits' lines kept):
  - `Data/Balance/Protagonists/Cleopastar.json`, 96 keys, read through `CleopastarNumbers`. Its sections are `ba`, `skill1`,
    `skill2`, `ult` (the Duat, its laser, the white hole, the void's drag), `arrival` (`stars` 5), `shots.star` (with its
    glide) and `shots.sun` (pull, flare, shot).
  - BalanceCheck's lint for her folder fell from 59 consts and 23 exports to 17 consts. `CleoDuatMirror`'s picture (30 %,
    21 stripes, 0.1 s) stays in code as presentation.
  - **Proof:** NumbersProbe identical (408 lines), plus six lines for the literals that moved.
  - **Checks:** BalanceCheck, CleopastarCheck, VfxCheck, RunWalkCheck, TestingCheck, and BossFightCheck run alone.
- **0.16.1** — **Pomegraknight's numbers in her file** (2026-12-03). Merged `claude/v015-pomo-733a20` (`0a96016`):
  - `Data/Balance/Protagonists/Pomegraknight.json`, 79 keys, read through `PomegraknightNumbers` (`N`). Its sections are
    `ba`, `skill1`, `skill2`, `ult` (Pome Grenade, still the placeholder), `arrival`, `shots.seed` and `statuses.firePatch`.
  - Her 33 numeric exports and the seed's and patch's exports are gone. The patch's drawn scale is derived from its
    width.
  - **Proof:** NumbersProbe matched line for line. It added three lines, one per literal that moved (the waves' 1 and
    1.5 s gaps, the 0.35 lift, the seed's knockback and stun), each equal to what it replaced.
  - **Checks:** BalanceCheck, PomeCheck, FlowCheck, Zone6Check, FeedbackCheck, RunWalkCheck, TestingCheck.
- **0.16.0** — **v0.16 begins: the numeric files' base** (2026-12-03). Merged `claude/v016-data-core-de2c7c` (`7c0f1a7`),
  T60 §8.1 part 1:
  - **The loader** `Fableland.Data.Balance`: strict, `basedOn`, `_` notes, cache, `Raw`, `Section`, `Forget`. Its text comes
    through Foundation's `ResText`. `BalanceRules` gives the suffix rules, and `BalanceRegistry` lists every file with its type.
  - **The shared files:** `Data/Balance/Shared/Fighter.json` (every fighter's movement feel, lives and ult charge) and
    `Shared/FoeLevels.json` (`FoeStats` keeps its API and reads it).
  - **Every body from its file:** `CharacterController` plays `body` and `magazine` from `NumbersPath`, and its numeric
    `[Export]`s are gone. The five protagonists have starter files (`body`, `magazine`). `CharacterTable` names them, and
    the ammo dictionary is gone. The `MaxHP` lines of `Pixolotl.tscn` and `Cleopastar.tscn` moved into the files.
  - **Moved whole:** the crab and the seagull (`Foes/Crab.json`, `Foes/Seagull.json`, the poop's numbers with the gull),
    and Sifu Pangda's kit (`SifuPangdaDef` became `SifuPangdaNumbers` and his file). The tsunami's fallback damping reads
    `Shared/Fighter`.
  - **Proof:** `NumbersProbe` printed the same 335 lines before and after (nine fighter scenes, the foes, `FoeStats`, the
    magazines, Sifu's 47 numbers). `BalanceCheck` OK (91 checks, 9 files). Its lint lists 187 consts and 91 exports still
    in code, for the kit sessions.
  - **Lead's rulings** on the session's eleven open choices: all kept; `BossCrab` gets a file of its own in part 2.
  - `CLAUDE.md` (a Conventions line, the check list) and `40-QA.md` §2 name the new check and the probe.
- **0.15.16** — **Pixolotl, round 3: the owner's answers** (2026-12-03, Fable). Merged `claude/v015-pixo-rewind-f62841`
  (`8eedbb9`):
  - **Shift no longer makes her invincible** ("Let's grain her a 40% dmg reduction for now"). While the tape rolls, a
    blow deals 60 %, banked: her HP stands still and the net lands at her arrival, after her arrival heal is worked
    out, so the tape never gives a rewind's blow back. A shove is void and a stun or trap does not take hold while
    the tape drives her; a silence lands. The 0.12 s plant gets none of it (it can be let go for free).
    `PixolotlDef.ShiftDamageReduction`.
  - **The arrival bubble takes one crowd control** ("She should immune a CC, so the bubble burst"). The first stun of
    0.3 s or more, trap or silence aimed at her does not land; the bubble is spent and bursts on her next frame
    (20 within 1.3 m). Kept at 3 s: the switch cooldown is 12 s.
  - **It bursts at the end of its 3 s too** ("After it enter its lifespan it also explode"), with the same 20.
  - **The ultimate's trails and paper figures all stand as the bubble forms;** a figure reached by its body snaps,
    folds edge-on and goes off in fourteen scraps of its colour (0.6 s, no sound).
  - **Engine:** one hook, `CharacterController.ShrugsOff(CrowdControl, seconds)` (base: false), and
    `RewindTimeline.ReachOf`.
  - **Decisions S1–S10** are in `Docs/_handoff/pixo-rewind.md`. S6 is the one to look at: a realm's silence taken
    by the bubble is off for that whole stay.
  - **Checks:** 13 on the branch, incl. PixolotlKitCheck 75, BossFightCheck 490 (tape parts 1c and 1d), VfxCheck 1750.
- **0.15.15** — **Cleopastar, round 3: the Duat's inside as the owner described it** (2026-12-03). Merged
  `claude/v015-cleo-121153` (`a30896d`). The owner: "No, the tesseract is incorrect … a camera tracing the main
  project position in the main realm … resized to 30% of the full screen. Its outliner is repeating the edge of
  the view with a delay of 0.1s, that has 21 (42 in total in both size) stripes, enlarging the view to 40% … Then
  pave densely the whole screen." Only `CleoDuatMirror` changed (presentation):
  - **The view:** a camera at the rider's way-out point, at a fighter's own zoom, drawn at 30 % of the screen.
  - **The stripes:** 21 a side. Stripe k is the view's edge as it was k × 0.1 s ago, drawn outward (clamped),
    growing the unit to 40 %; moving ripples the edge outward over 2.1 s.
  - **The paving:** the unit tiles the whole screen with no gaps, the middle tile on the rider. The round-2
    windows, strands and porthole are gone.
  - **Cost:** the view renders at its drawn size; only its edges are kept (a 21-row ring, ~90 KB, read back at
    10 Hz); one quad, at most two texture reads a pixel.
  - **Pictures:** `Docs/_handoff/cleo/r3/`.
  - **Checks:** CleopastarCheck 68, VfxCheck 1726, BossFightCheck 390 (on the cleo branch).
- **0.15.14** — **PumpKing, round 3: the owner's answers** (2026-12-03). Merged `claude/v015-pumpking-9cad91` (`ca280c8`):
  - **The BOSS's Shift recharges in 10 s** ("Make it 10s"; `BossSoulCooldownSeconds`); the protagonist keeps 14 s.
  - **A throw's three heads fly 20° apart** ("9 is too small. Make it 20"; `BossHeadSpreadDegrees`).
  - **Heads falling together lose force.** `PumpKingHead.VolleyScale`: per body, a hit from another head
    within 0.5 s of a head's full hit deals 25 %. The window opens only on a full hit and counts physics
    ticks; a head's own contact and blast count as one head; the shove stays whole.
  - **What 20° does:** from the back tower the three heads burst 38 m apart over 1.8 s, so only the aimed
    head reaches the player. From the front tower they burst 2.4 m apart over 0.18 s, inside the window,
    so the rule bites there.
  - **Kept:** the castle ("After all we'll rework on this map. Keep it current is good."), soul home, the ladder, no redraw.
  - **Checks:** BossFightCheck 475, with a new volley probe (blasts of 50.0, 12.5, then 50.0 on a still crab, and
    the `volley 20°` lines); PixolotlAnimCheck 264.
- **0.15.13** — **The v0.16 plan, and round 3 asked for** (2026-12-03, docs only). The owner answered all 26 `r2-*`
  decisions: eight changes, building in the `pumpking`, `pixo-rewind` and `cleo` sessions (ledger
  `Docs/_handoff/lead/v015_round3.md`). They then set v0.16: "complete the 'dictionary' of everything, foes, protagonists,
  items, boss and realms … leave room for labels of protagonists skill … create a numeric file for each identity
  (protanogist, boss, foes)". New: `Docs/Tech/T60-DATA-FILES.md`, the design.
  - **Numeric files:** `Data/Balance/<Kind>/<Id>.json`, standard JSON, with `_` keys as notes and units in key
    suffixes. The fixed fighter sections are `body`, `magazine`, `ba`, `skill1`, `skill2`, `ult`, `arrival`, …;
    `basedOn` inheritance means a boss file is its protagonist's file patched.
  - **The loader** reads strictly: an unknown key, a missing key or a wrong type fails.
  - **Kits read through an instance,** so a boss can differ.
  - **Dictionary entries:** `Data/Dictionary/<Kind>/<Id>.json`, words only. Numbers come from the numeric file or
    the registry row; every protagonist ability has an empty `labels` placeholder.
  - **Checks:** `BalanceCheck` and `DictionaryCheck`.
  `HANDOFF.md` §0 now says v0.15.12 is pushed.
- **0.15.12** — **Pixolotl, round 2: the owner's review answers** (2026-12-03). Built on Fable at
  medium effort. Merged `claude/v015-pixo-rewind-f62841` (`9bab450`); one conflict, `Docs/Audio.gdd` (each kit's newest row kept); `CleoSun.Rewind.cs`, written in parallel, now says its side (`RewindSide => _side`: Shift and the ultimate both leave her sun alone):
  - **Shift takes her side only** ("It's too overpower if she can also rewind enemies using only
    shift … refrain "everything" to "everything related to her""): her, her bubbles and her side's
    shots (what another protagonist fired before the Tab). Foes, bosses, their shots, the waves and a
    loose DD play on. One switch, `PixolotlDef.ShiftScope` (`Own` / `Side` set / `Field`), read in
    `Pixolotl.ShiftOrder()`. The tape now runs partial rewinds (`RewindTimeline.Begin(RewindOrder)` →
    a `Run`); each hook says whose it is (`IRewindable.RewindSide`).
  - **The owner's ultimate replaces Tiempo Muerto** (removed; its shell art, pop strip, sounds and
    `super` clip reused), `PixolotlTimeBubble.cs`, name proposed **Camino de Cempasúchil**: a 1.5 s cast
    (a wave marks 8 m round her, a bubble grows from her to it; both follow her); when it forms,
    everything inside on the tape and not hers takes 20, is held 0.5 s, then wound back 3 s along its own
    path at Shift's pace, unable to act; HP follows the tape down only and is held, damage and healing
    banked to the release; paper-cut figures in random paper colours where a body used something, and a
    trail for everything caught; she gets back half the HP she lost in the last 3 s. Not the dead, not
    props, not what is invincible. `CharacterController.CurrentHP` and `BaseFoe._hp` became properties
    with a one-line gate (`HeldHp`).
  - **Her arrival soaks**: a bubble that takes 75 % of damage falling to 0 over 3 s; crowd control (a
    stun of 0.3 s or more, Trapped, silenced; not a flinch, shove or slow) still lands and bursts it for
    a bubble's 20.
  - **The integrator:** `PixolotlAnimCheck`'s new PumpKing head probe tapped Pump every 30 ticks, the
    pump's own 0.5 s cooldown, and failed once on the merged tree ("he did not pump to 3"); it now taps
    when `PumpReady`.
  Checks on the merged tree (scratch HOME): build 0 warnings, 0 errors; BossFightCheck 473 (13 bosses, the tape probe); PixolotlKitCheck 68;
  PixolotlAnimCheck 264 (three runs after the pump probe's fix); CleopastarCheck 68; PomeCheck 27; RealmCheck 44;
  Zone6Check 115; FeedbackCheck 246; VfxCheck 1739; AudioCheck 1206 (8.57 of 9.00 MB); TestingCheck 90;
  FlowCheck 100; RunWalkCheck 2163; MapContentCheck 3419.

- **0.15.11** — **Cleopastar, round 2: the owner's review answers** (2026-12-03). Merged
  `claude/v015-cleo-121153` (`0dbf61f`); one conflict, `Docs/Audio.gdd` (both sessions' rows kept):
  - **Heliacal Rising** replaces Royal Audience as her Tab arrival ("Just shoot stars in 5 directions,
    and bounce back enemies within 2m"; "the same as she walks out from the black hole"): foes within
    2 m thrown back at 8 m/s × poise (no hit, stun or damage), then the white hole's five gliding stars.
  - **Nut's Decree shoots a shining sun** ("the sun is just a stronger bullet she can fire at
    anytime"): it flies a gliding star's line (20 → 40 m/s, 3 s), still pulling foes and absorbing stars
    it touches, and flares at its level on a foe, solid ground or its line's end. Aimed at its own disc,
    the Decree feeds it instead. `CleoSun.Rewind.cs` puts it on the tape.
  - **Caught stars graze** foes they touch on the way: 10 each, once per foe per star, never exploding.
  - **The laser runs both ways** through her way-out point, edge to edge; refused (free) only when the
    whole line misses the map.
  - **The Duat's inside is the tesseract** of the owner's Interstellar stills, read in 2D
    (`CleoDuatMirror`'s shader): live windows (4.5 m) graded amber, brown and steel in a drifting
    lattice; each window's edges smeared outward into time strands; a second lattice receding down the
    corridors toward a wandering vanishing point; a porthole round the rider always showing their way
    out. ≤ 3 texture reads a pixel, the same single render. The stills are not in git.
  Checks on the merged tree (scratch HOME): build 0 warnings, 0 errors; CleopastarCheck 68; RealmCheck 44;
  BossFightCheck 391; FeedbackCheck 246; VfxCheck 1726; AudioCheck 1206; TestingCheck 90; RunWalkCheck
  2163; FlowCheck 100.

- **0.15.10** — **PumpKing, round 2: the owner's review answers** (2026-12-03). The owner answered every
  decision on the v0.15 review page and sent two Interstellar stills for the Duat's inside; the ledger
  of all 46 answers, verbatim, with the lead's readings is `Docs/_handoff/lead/v015_round2.md`. Merged
  `claude/v015-pumpking-9cad91` (`b661b84`), no conflict:
  - **Soul Form flies 10.5 m/s** ("50% burst … room to escape"); 4 s and 14 s kept.
  - **Shift bursts only the head on his neck**; a head in flight flies on and goes off on contact.
  - **His head stays on his body** (the approved plan, built: `PumpKing.Neck.cs`): it grows from its jaw
    on a seat inside the collar; the seat follows a collar key on every frame of idle, walk and jump
    (`Tools/pumpking_head/neck_rig.py`); the collar's front is drawn over the head's base from his own
    frame; a capped spring (lag ≤ 3 px, tilt ≤ 5°, a landing squash). No redraw; nothing spent.
  - **The BOSS** throws three heads 9° apart, his Shift cools in 8 s, he aims by flying the real head,
    and a new "soul home" rule flies him back when knocked 7 m under his perch. **His castle**
    (`Maps/horror_pumpkings_castle.json`, `build_maps.py`) is rebuilt: a 45° terraced climb 24 m up and
    two staggered towers, 6 m and 28 m (equal towers caught each other's heads); RunWalkCheck's
    perch-distance bound is 32 m.
  - Also here: **Pome Grenade is marked a placeholder** in `Pomegraknight.gdd` (the owner: "I'll design
    their Ult later").
  Checks on the merged tree (scratch HOME): build 0 warnings, 0 errors; BossFightCheck 391 (on the new
  castle he hits a player 38 m out and 38 m down within two throws); MapContentCheck 3419; RunWalkCheck
  2163; Zone6Check 115; FeedbackCheck 246; VfxCheck 1726; AudioCheck 1206; TestingCheck 90;
  PixolotlAnimCheck 264 (a new head-on-body probe).

- **0.15.9** — **Cleopastar's review fixes; v0.15 ready for the owner's review** (2026-12-02). Merged
  `claude/v015-cleo-121153` (`32f6e9e`), no conflict: the review's seven findings on her kit, each with
  a probe that failed by name when its fix was reverted — Duat riders always come out in open air on
  the map (`BodyPlacement.OpenAirNear`, proven on two real maps, a diving seagull included); props and
  Māra's images never ride (`RealmInstance.CanRide`); Q refused (free) inside another sub-realm; a
  close with a freed rider; Royal Audience after the arena hydrates her; a laser that cannot reach is
  refused (free); her cooldowns and her stars' thrower across a Tab. `CleopastarCheck` 64,
  `RealmCheck` 44. The owner's review page is published:
  https://claude.ai/artifact/UQepfySUxZR8bAgtaHF7De (source `Docs/_handoff/lead/v015_review_page.html`).
  `HANDOFF.md` §0 rewritten as "Start here — v0.15.9".
- **0.15.8** — **Fixes from the v0.15 review** (2026-12-02, the integrator). Two read-only Fable
  reviews of the four landed kits; six of Pomegraknight/PumpKing/Pixolotl's findings acted on:
  PumpKing's Soul Form no longer keeps the base's velocity (a jump or pushes taken as a soul threw
  him when it ended; new boss-check probe `ProbeSoulKeepsNoMomentum`, mutation-proven); his Tab-in
  shove skips invincible bodies and respects a BOSS's poise; `shield.hit` at most every 0.1 s;
  invincible foes no longer burn (`BaseFoe`); Tiempo Muerto seals bodies only, never props; the
  tape's cost probe holds its worst tick to T40's frame budget. Not changed: a foe already dashing
  finishes its dash through a Tiempo Muerto seal (BaseFoe lets started skills finish through any
  stun by design) — a question for the proposed ult. Cleopastar's seven findings went to her
  session.
- **0.15.7** — **The v0.15 docs folded in** (2026-12-02, the integrator). `Docs/Feedback.gdd` §6.8 (Pixolotl)
  and §6.9 (Cleopastar), §6.1 and §9 now name only Sifu Pangda as unwired; `Docs/Audio.gdd` §6 and
  `Docs/VFX.gdd` §5 rows for the wired kits; `Docs/Realms.gdd` §12b (the Duat Gate, the second
  sub-realm) and T50 §13 (the realm flags, events, the tape's rule); "Apep's Maw" retired in
  70-MERCHANDISING. The owner's review page (every v0.15 decision with Keep / Change and a note) is
  written but NOT yet published: `Docs/_handoff/lead/v015_review_page.html`, with its pictures mapped
  from `Docs/_handoff/<session>/` (see the file's `img/...` paths). Docs only; v0.15.6's checks stand.
  Not done when the usage limit was reached: the two read-only review agents' findings (Cleopastar
  and realms; Pomegraknight, PumpKing, Pixolotl), `HANDOFF.md` §0's rewrite, publishing the page.
- **0.15.6** — **Pixolotl's Shift rewinds the field like a tape** (2026-12-02). The owner: "Pixo
  gradually travel reverse time, and all its bullets act the same. The reverse should be in motion
  … like rewinding the tape, everything go back through the trail, until to the timepoint when they
  are created … The bullet from the previous protagonist should also rewind … it cannot rewind
  before its show up time … Let the session read the GDD and come up with its own idea." Built on
  Fable at medium effort, as asked. Merged `claude/v015-pixo-rewind-f62841` (`41bd3f0`), which had
  merged v0.15.5 and fitted itself to the other kits' final code; no conflict here:
  - **The tape** (`Scripts/Gameplay/Combat/Rewind/RewindTimeline.cs`, `IRewindable.cs`): in a fight
    whose party has her, every physics tick records where each thing that travels is (fighters,
    foes, bosses, every projectile of both sides, the two waves, a loose DD) in a 3 s ring, ~44
    bytes a sample, 0 bytes allocated, 26–41 µs a tick recording and 125–154 µs rewinding with 95
    things. Each kit joins through a `*.Rewind.cs` partial beside it.
  - **Shift** (`Pixolotl.Rewind.cs`): held, a 0.12 s catch, then the tape rolls back at 0.4×
    rising to 1.5× and everything travels back along its own path, never past her show-up (spawn
    or Tab); a projectile wound past its launch is unspawned with no refund (a head or a star
    without a blast); outcomes are never undone (damage, deaths, statuses, cooldowns, ammo, ult);
    what stays where it was put (a sun, a laser, burning ground, a realm's door) is not on the tape;
    a realm transfer always wins over the tape. Her arrival is kept (half the HP lost since then,
    25 and 1 s Trapped in the 3 m square). Her eight frames and their ghosts are gone; a papel
    picado garland (`PapelPicadoTrail.cs`) is drawn along her path and reeled in.
  - **Look and sound:** `RewindTapeView` (the picture slips, fringes and pales like old tape; the
    HUD untouched), cues `shift.catch`, `shift.rewind`, `shift.arrive`, `rewind`,
    `rewind.unspawn`.
  - `ProbeTheTape` in the boss check (386 checks; mutation runs failed it by name), a filming tool
    `Scenes/Dev/RewindCapture.tscn` (`--fixed-fps 60`). `Docs/Pixolotl.gdd` v1.5. Record:
    `Docs/_handoff/pixo-rewind.md`.
- **0.15.5** — **Cleopastar's v0.15 pass: 7 m/s, small stars through platforms, the Eye of Ra (E),
  the Duat Gate (Q), Royal Audience** (2026-12-02). The owner: "Her E becomes a real sun, that
  [pulls] all the stars and foes around it towards it … Her ult change to pop out blackholes … the
  ratio in the sub realm is 0.5 … Everyone can enter the blackhole for 3s … a white hole … Inside
  the blackhole, Cleo can still fire stars, but in the main realm it will be replaced by a straight
  line laser … If anything unclear, you can just design it yourself, then let's discuss." Merged
  `claude/v015-cleo-121153` (`6255c7a`); one conflict (both sides adding hit rows in
  `VfxTable.Hits`), both kept:
  - **Speed** 7 m/s; **stars** drawn 0.8 m (a star-fruit slice), 2 m foe trigger, a 0.2 m terrain
    probe on Ground only (one-way platforms are crossed); the foe that sets a star off always takes
    its blast.
  - **Eye of Ra** (E, `CleoSun`): the star nearest her aim becomes a sun; stars at rest within
    10 m drift in at 1.5 m/s, foes within 3 m are pulled at 4 m/s; up to 4 absorbed (level 5),
    growing in size, ranges, pull and damage (ticks 10 → 25); flares on E again or after 8 s.
  - **Duat Gate** (Q, `CleoBlackhole` + realm `realm.pl.duat`, ratio 0.5): drifts 1.5 m/s along
    her aim for 10 s through everything; anyone who touches it rides 3 s, once, in a zero-gravity
    void whose view is the battlefield in windows on black; faint starlight marks each rider's way
    out; out through a white hole (3 m, 40, 8 m/s); she comes out with 5 gliding stars; her BA
    inside is a laser on the battlefield (0.6 s warning, 1.2 m wide, 70, to the map's edge, through
    anything).
  - **Royal Audience** (Tab-in): foes within 3.5 m kneel 0.5 s and take 20.
  - Realm engine: `RealmDef` flags `BorderExit` / `OneRideEach` / `Window`, `RealmInstance` events
    and ride hand-over, `RealmView` hides the battlefield's backdrop inside a realm. VFX/SFX/feel
    rows for every cue; star and sun sprites (`Tools/cleo_fx/cleo_fx.py`). GDD v3.0. New check
    `res://Scenes/Dev/CleopastarCheck.tscn` (43); `RealmCheck` gains a passage probe. Record:
    `Docs/_handoff/cleo.md`.
- **0.15.4** — **Pixolotl's v0.15 pass (everything but Shift): 7 m/s, bubbles that catch foes wide
  and pass platforms, her art and sounds, a Tab-arrival bubble, a floaty fall, a proposed ult**
  (2026-12-02). The owner: "Pixo and Cleo are moving too fast … their bullets are too big, sometimes
  collide with the platform and then disappear … detection range to foes should be big, but
  detection for grounds should be smaller … bullets should go through the platforms." Merged
  `claude/v015-pixo-0a1deb` (`9db82c7`), no conflict:
  - **Speed** 10 → 7 m/s (E's 1.5× local time makes it 10.5).
  - **Bubbles:** drawn 0.9 m (Unity's own bubble art, cut by `Tools/pixolotl/cut_bubbles.py`), a
    2 m foe trigger (her coverage unchanged), a 0.4 m terrain core on Ground only — one-way
    platforms are passed, solid ground pops; named hit `ba.bubble`; a pop cue.
  - **Burbuja de Llegada** (Tab-in): a 2.6 m bubble for 2 s swallows the first hit whole, then pops
    for 20 within 2.5 m. **Floating identity:** 0.45 gravity when falling in the open (Down cancels
    it) and a drawn 0.2 m hover over a shadow; her collider is unchanged.
  - **Tiempo Muerto (a proposal):** the full ring; a wave to 8 m seals foes out of time (10, stunned
    and silenced to the end), 3.4 s later every seal pops for 60. Unity's unused `Pixo_super` sheet
    is its pose.
  - VFX/SFX rows for every cue but Shift's. GDD v1.4 (not its Shift section). New check
    `res://Scenes/Dev/PixolotlKitCheck.tscn` (49). Record: `Docs/_handoff/pixo.md`.
  - **Integrator:** the boss check's slope climb in "the fight" (its player is the arena's
    Pixolotl) failed every run on the merged tree: she was set down from a height and was still
    falling inside the counted stretch at her new speed and fall. The probe now counts from her
    first tick on the slope (KNOWLEDGE v0.15.4).
- **0.15.3** — **PumpKing's v0.15 pass: the head bursts on contact, Shift is an invincible soul
  that blows the head at once, and a plan for his head on his body** (2026-12-02). The owner: "His
  head is not attached to the body … give me a plan … (only plan is enough) … For his BA, let's
  remove the bouncing effect. It explode on hit. For his shift … He gain invincibility, and his head
  explode immediately once he use the skill." Merged `claude/v015-pumpking-9cad91` (`35a00d2`), no
  conflict:
  - **The plan, not built:** `Docs/Art/PumpKingHead.md` with contact sheets of every head stage on
    every body frame (`Docs/_handoff/pumpking/head_*.png`, `Tools/pumpking_head/contact_sheets.py`).
    Recommended: grow the head about its jaw (it sinks up to 21 px at five pumps today), key a collar
    socket into every clip, draw the collar in front of the head from the body's own frames, then a
    capped spring — no new animation, no rig.
  - **BA:** the head is a lobbed bomb that goes off on its first contact (a foe, ground, walls,
    ceilings; a one-way platform only from above); BA again = an air burst; no bounce, roll or
    still-timer; 4 s lifetime; the 3 m / 50 / 15 m/s blast unchanged.
  - **Shift:** no windup; the head in flight bursts where it is, else the one on his neck at his
    neck (a real blast), then a 4 s invincible headless soul at 8 m/s; cooldown 14 s. The boss lost
    "detonate" and "call back" (his heads reach ~12 m from the balcony now).
  - **Tab-in "Make Way for the King":** foes within 3 m shoved out at 15 m/s, no damage, +1 pump.
  - A VFX, sound and feel row for every cue of his kit and the Black Prison's; the prison's pumpkins
    wear his head's still. GDD v1.8; FOES §8.3/§8.5; `Docs/Feedback.gdd` §6.
  - Capture tool `Scenes/Dev/PumpKingShots.tscn`. Record: `Docs/_handoff/pumpking.md`.
  - **Integrator:** with two kits' sounds merged, the audio memory passed 8 MB (8.07), as
    `Docs/Audio.gdd` §11 foresaw; the budget is now 9 MB and the five protagonists' share 4.5 MB
    (decision in §15; the party hold of §14 stays the way back). The boss check's prison probe waits
    on frames after a tap (it failed once in three on the merged tree).
- **0.15.2** — **Pomegraknight's v0.15 pass: the owner's Fire Tornado clip, a spin she moves in,
  higher seeds, burning ground** (2026-12-02). The owner's v0.15 brief ("Pomo: Here comes the new
  animation of her fire swirl … she should be able to move when using that skill, or jump, just
  like normal. Pomo's seed (E skill) current height is too low. And also if she is burning, her
  seeds should also burn the ground"; plus effects, sounds, missing sprites and "make their design
  complete" for every protagonist but Sifu; "You are in charge of everything"). Run as five
  parallel sessions from `claude/v0-15-protagonist-perf-737039`; this is the first landing, with
  the lead's `c772692` (a virtual `CharacterController.OnSwitchedIn()` for each kit's Tab arrival).
  Merged `claude/v015-pomo-733a20` (`85f334e`), no conflict:
  - **The spin:** the owner's Rika take (copied to `Pome_tornado/_rika/tornado_owner.png`, a new
    path so the main checkout's untracked original never collides) cut into `tornado_in` /
    `tornado_loop` / `tornado_out`; no control lock — she walks, jumps, turns and drops through
    platforms while the 8 × 2.5 m box goes with her; BA is held mid-spin, E/Shift/Tab/ult still
    work; her sprite draws over the effects while she spins.
  - **Seeds:** 18.2 m/s under 30 m/s² on a 70°–110° fan (was 10 m/s, 37.5, 50°–130°): the upright
    seed rises 5.4 m above the fire point; the fan lands 0.8–6.9 m from her.
  - **Fire patches** (`PomeFirePatch`): a burning seed coming down on Ground or a Platform lights
    1.5 × 0.6 m for 3 s that sets bodies hostile to the seed's side Burning 1.5 s (refreshed every
    0.25 s); no stacking, a seed within 1 m of a live patch renews it, at most 12.
  - **Presentation:** rows for every new cue; a ruby aril seed sprite and its burning look, the
    patch's four frames (`Tools/pome_art/draw.py`, $0).
  - **Design:** Tab-in **Pomegranate Drop** (she lands Burning; 3 m burst, 20, Burning 2 s) and a
    **proposed** ult, **Pome Grenade** (80 in 5 m, 16 burning seeds) for the owner to judge.
  - New check `res://Scenes/Dev/PomeCheck.tscn` (27). Record: `Docs/_handoff/pomo.md`.
- **0.15.1** — **GPT Image 2.5 through OpenAI's API, without Tripo** (2026-12-02).
  - **Why:** Tripo was down to 240 credits. The owner asked: "what is the cheapest, and more
    reliable, easiest way", then said "Yes, write it" and "Yes, land it".
  - **The tool:** Tripo's "GPT Image 2.5" is OpenAI's `gpt-image-2.5-sunburst`/`-flare`, and
    `Tools/openai_image/openai_image.py` calls it directly.
    - Commands: `plan` (a free estimate by OpenAI's own token formula), `run`, `one`, `batch`
      (half price), `check` and `keycheck`.
    - It reads the same recipes as `fetch_tripo_images.py` and files pictures the same way; rows
      carry `usd`.
    - `Docs/Art/OpenAIImages.md` is the manual: setup, prepaid top-up, models, costs, failures.
  - **The first real run** (12 pictures for $0.83, then the windmill for $0.12):
    - Sunburst matches Tripo's look, xhigh cuts layers cleanest, and Flare pulls in other layers.
    - About $0.05 a picture at high, against Tripo's $0.13–0.20.
    - The windmill's tower and sails were cut by `vk_objects.py` unchanged.
    - The side-by-side pictures are in `Docs/Art/StyleExploration/apicompare/`.
  - **Also:** `realm_homes.py` adds API dollars to a realm page's ledger. Record:
    `Docs/_handoff/openai-image.md`.
- **0.15.0** — **v0.14 closed; v0.15 begins.** The owner (2026-12-01): "All map finished? Let's merge
  and push. After everything, version bump to 0.15." Every session branch was already landed (the
  last in 0.14.8); the version trio and the hand-off only: `HANDOFF.md` §0 is rewritten as the next
  chat's start (where the work is, what v0.14 delivered, what is open for the owner, the sessions,
  how work lands, the checks); the v0.14 line moved to §0a, v0.13's to §0b. v0.14 delivered map
  format 4 and the reworked editor (objects anywhere with drawn colliders, motion, behaviours, events;
  the collider studio; the classified library; a paint-program layout), the Vanilla Kingdom's art in
  look C (85 kinds, backdrops, grounds) and its ten designed maps with compact variants of four,
  replacing every VK map shipped before (0.14.1–0.14.8 below).
- **0.14.8** — **The Vanilla Kingdom's grass and terrace grounds** (the owner: "make the ground", then
  "Land and push"). `claude/vk-art-kit-aaf05d` (`1f0486a`): `ground.vk_grass` (a sunlit grass lip over
  ochre soil and pale stones) and `ground.vk_terrace` (a limestone coping over a whitewashed wall), each
  a layered strip atlas in the format of the realm's other grounds (four depth rows × four groups of
  left / mid / right / peak, cut from one strip so every seam matches) with a 1:2 slope block
  (`*_slope`); `VanillaKingdomGroundTileSet`, `Tools/realm_art/vk_grounds.py`. Swapped into H1, L3, B2,
  B2 compact (grass) and H2, H2 compact (terrace). Two Tripo images; the monthly allowance refreshed,
  240 credits left. Open: H1's slopes are still steps (the slope blocks are not laid yet); below the
  top 2 m both bodies are the plain streaked fill the quay and walk use. Checks: content 3419, run 2163.
- **0.14.7** — **Compact variants of four VK maps, beside the maps as built** (the owner: "For map
  you may copy and edit. Keep all the variants then I'll choose."). `claude/vk-maps-5e5338`
  (`98c324e`): `vk_harbour_quay_compact`, `vk_market_day_compact`, `vk_bell_terraces_compact`,
  `vk_royal_garden_compact` at the design's sizes, all in the pool until the owner picks; two scaled
  kinds made by `Tools/map_objects/scale_kind.py` (`vk.lighthouse_small` 75 %, `vk.bell_tower_small`
  60 %, its belfry reached without the cypress lifts); side-by-side pictures in
  `Docs/VanillaKingdomMaps/maps/variants/`. Checks: content 3405, run 2163, boss 298, testing 90,
  editor 90.
- **0.14.6** — **The Vanilla Kingdom's ten maps, with their art, are its whole pool; the editor is
  tidied** (the owner: "you may edit the map, the editor cleanup and land them all"). One merge of
  `claude/vk-maps-5e5338` (`914f7ab`: S1 Sunset Beach, H1 Windmill Hill, L1 Fishermen's Row, B1 Castle
  Sea Wall, S2 Harbour Quay, L2 Market Day, L3 Pomegranate Orchard, H2 Bell Terraces, H3 Arcade &
  Canal, B2 The Royal Garden — `Maps/vk_*.json`, built by `Tools/realm_maps/build_vk_maps.py` with
  backdrops, art objects, motion, behaviours, S1's tsunami, nests by foe, goals by mission and
  perches; pictures in `Docs/VanillaKingdomMaps/maps/`) — which retires the eleven old VK maps
  (`beach_*`, `seashore*`, `harbour_town`, `castle_sea_wall`, VK's band-map row) and the greyboxes —
  and `claude/object-library-f50efd` (`01b3e75`: no bottom dock in any mode, the tile palette a tab
  of the right column, each layer's settings behind a ⚙, an icon top bar with the realm's tag;
  `objectkit from-art` carries "buildings pass through"). Open: no grass or terrace ground (H1, H2, L3,
  B2 borrow `ground.grass` / `ground.vkc_walk`), the run check does not walk claim points, the
  Orchard backdrop's second sun; the owner's own saved maps include four old VK maps a run can still
  deal. Records: `Docs/_handoff/vk-maps.md`, `object-library.md`. KNOWLEDGE v0.14.6.
- **0.14.5** — **The classified object library, a paint-program editor, buildings that pass
  through, and every VK motion** (the owner: "Yes" to landing; they had approved the editor in its
  session). Two merges: `claude/object-library-f50efd` (`bd29c6f`) — a catalogue per realm
  (`Assets/Objects/<Realm>/<realm>.catalogue.json`: areas and order) plus facts derived from each
  kind (standable, solid, soft, hides, moves, interactive, hazard), the palette browsing realm → area
  → category with variant families as one tile, coloured filter dots, search, favourites and recents,
  a large collider preview; the editor laid out like a paint program (a six-icon rail with tool
  groups and names after 2 s, the library and layers as tabs, drag a tile onto the map); the
  collider studio's ellipse, rectangle and rubber-band polygon; VK buildings pass through (bodies do
  not collide, their tops are one-way; the owner, 2026-12-01). Then `claude/quizzical-sammet-0a796b`
  (`b8b2854`, on `claude/unruffled-robinson-908355`): the art sidecars' motions in the kinds (the
  boats bob, the crane's net rides its loop with the trolley following, the bell swings when rung,
  the flame flickers, the jet surges), moving bodies synced to physics finally move, and each placed
  copy runs its own clock and part motions (`PhaseSec`, `PartMotions`, `follows`). The two doc
  conflicts (40-QA, MapObjects decisions) kept both sides. The map browser and the new-map dialog now
  name the realm "Vanilla Kingdom" (it said "Beach"; the owner: "VK needs a tag"). Records:
  `Docs/_handoff/object-library.md`, `vk-object-motion.md`, `vk-copy-motion.md`. KNOWLEDGE v0.14.5.
- **0.14.4** — **Every VK art piece is a placeable object.** `objectkit from-art` rigged the 79
  remaining sidecars into kinds (85 VK kinds with the windmill, the miller's hut and the four castle
  pieces): 67 standable lines, 44 solids, 27 soft volumes, 14 screens, behaviours `temporary` ×6,
  `springboard` ×4, `shake` ×3, `bell`. The converter now names a kind by its file (`vk.<file>`),
  keeps the catalogue entry as `family` (16 families of variants) and maps the art's behaviour and
  tag words to the engine's; `ColliderTags.Known` takes the later kits' descriptive tags. Six
  showcase dev maps, one per kit (`Tools/map_objects/build_vk_showcase.py` →
  `Maps/Dev/vk_kit_*.json`), and their in-engine pictures
  (`Docs/Art/Realms/VanillaKingdom/ingame/kits_in_engine.jpg`); the at-scale sheet of every piece
  (`objects_at_scale.jpg`). KNOWLEDGE v0.14.4.
- **0.14.3** — **The map editor's object tools, moving and interactive objects, and the Vanilla
  Kingdom's object art** (the owner: "yes" to landing both). One octopus merge, no conflict:
  `claude/map-objects-engine-5cb372` at `bce6fd3` (phases 2–5 of `MapObjects.gdd`, with v0.14.2
  already merged back) and `claude/vk-art-kit-aaf05d` at `470bc4b`. Engine: the editor's Objects
  mode (palette, place, pick by art, move, turn, flip, attach, inspector, overlays, snap), the
  collider studio (pens, shapes, Top edge, Trace, sockets, drop test, save to `res://`) and
  `objectkit` from-art, objects drawn by `render_map_preview.py`; motion on the fight clock (rotate,
  pendulum, bob, path) with riders and attached goals carried and a moving soft volume carrying
  what is inside, previewed in the editor; behaviours `temporary`, `springboard`, `shake`, `bell`,
  `breakable`; screens and sky cover hide bodies from foes' sight; the `tsunami` map event on calm
  or linger; a nest's `foe` filters the spawner; a content-check rule that every water object has a
  bed. New checks `ObjectEditorCheck`, `ColliderStudioCheck`. Art: 81 VK objects in look C
  (`Assets/Objects/VanillaKingdom/`, 87 sprites with parts, each with a measured `.art.json`), the
  four area concepts the owner approved (`VKC-VK-BEACH-A`, `-HILL-A`, `-ORCHARD-A`, `-GARDEN-A`), four
  backdrop sets (Beach, Hill, Orchard, Garden) and `ground.vk_sand`; 1,000 Tripo credits, 80 left.
  The windmill's sails now turn clockwise (+20°/s: positive is clockwise on screen). Records:
  `Docs/_handoff/map-objects.md`, `Docs/_handoff/vk-art-kit.md`. KNOWLEDGE v0.14.3.
- **0.14.2** — **Map objects, phase 1, and the ten Vanilla Kingdom greyboxes** (the owner: "Yes,
  land it"). The `map-objects` session's phase-1 commit `a0e570d` (branch
  `claude/map-objects-engine-5cb372`) merged `--no-ff` with no conflict: map format 4 (`Objects`
  on layers, `Bounds`, `Events`; a map using none is still written byte for byte as format 3),
  object kinds as files at `res://Assets/Objects/**/<name>.object.json` with every collider
  geometry of `MapObjects.gdd` §4 sampled by one rule, `ObjectPlacement`, one physics pass for the
  Playtest and the arena (`MapObjectPhysics`), sealed bounds, the tile-kind adapter, a goal's `for`
  (which missions use the point), greybox and marker kinds, four castle pieces rigged on their art,
  `mapkit.ObjectMap` (maps in metres), `Tools/map_objects/objectkit.py`, the objects part of the
  content check and `MapObjectShots`. Its record: `Docs/_handoff/map-objects.md`. Then the greyboxes:
  `Tools/realm_maps/build_vk_greyboxes.py` turns `Docs/VanillaKingdomMaps/blueprints.json` into
  `Maps/Dev/vk_<name>_greybox.json` (ten dev maps, never dealt to runs); the harbour and canal
  blueprints gained the seabed they lacked; in-engine overviews in
  `Docs/VanillaKingdomMaps/greybox/`. KNOWLEDGE v0.14.2 (eight caveats).
- **0.14.1** — **The Vanilla Kingdom's map pool and the map-object editor, designed** (docs and a
  sketch tool; no game code). The owner (2026-11-30) asked for ten VK maps in tiers (port, lower
  ground, higher ground, boss; at least two each), each with its own "language", replacing every VK
  map shipped today, and for a map editor that places objects freely and gives each object its own
  drawn collision (lines, curves, functions), with moving and interactive objects to come.
  `Docs/VanillaKingdomMaps.gdd`: S1 Sunset Beach (the original Unity beach remade: crab-safe loungers,
  temporary clouds, the tsunami on calm), S2 Harbour Quay, L1 Fishermen's Row, L2 Market Day,
  L3 Pomegranate Orchard, H1 Windmill Hill (the owner's design), H2 Bell Terraces, H3 Arcade & Canal,
  B1 Castle Sea Wall, B2 The Royal Garden; the object catalogue; questions Q1–Q5. Coordinates:
  `Docs/VanillaKingdomMaps/blueprints.json`, drawn by `Tools/realm_maps/blueprint_sketch.py`.
  `Docs/MapObjects.gdd`: map format 4 (terrain stays on the grid; objects anywhere; object kinds in
  `res://` carry art, colliders, sockets, parts, motion and behaviours), the editor's Objects mode,
  the collider studio, checks, budgets, five build phases.
- **0.14.0** — **v0.13 closed; v0.14 begins.** The owner (2026-11-30): "we can jump to v 0.14 now.
  Main page and save page all done. Then we'll start a new chat". The version trio and the hand-off
  only: `HANDOFF.md` §0 is rewritten as the next chat's starting point (where the work is, what
  v0.13 delivered, what is open for the owner, the sessions, how work lands, the checks); the v0.13
  line moved to §0a. v0.13 delivered the Vanilla Kingdom's foes, maps and live water, the run map
  on the torn pages, the title page, the save book and Testing mode (0.13.0–0.13.7 below).
- **0.13.7** — **Zone 6 with nothing to continue opens the save book** (the owner, 2026-11-30:
  "Yes, the book"). With no save, or a last save that will not load, clicking the typhoon opens the
  book on its first page (the quill starts a new game) or on that save's smudged page
  (`SaveBook.Open(host, slot)`); the old slot panel opens only if the run system is missing. The
  title page check tests both cases. Docs: `Docs/MainPage.gdd` §6, `40-QA.md`, `HANDOFF.md` §0.
- **0.13.6** — **The save book, and the look of Endless darkness.** The save book session's branch
  (`claude/agitated-bell-645e4a`, two unversioned commits on v0.13.3) merged on the owner's "Keep
  an eye on the sessions, and merge and push them once finished", with no conflict, and wired to
  the title page: zone 5 (Pomegraknight) opens it (`SaveBook.Open` in `MenuController.OnZonePressed`).
  The book (`Docs/MainPage.gdd` §5b; `Scenes/SaveBook.tscn`, `Scripts/Menu/SaveBook/`): three save
  pages that cycle, written with the curl of the page (the fighters' HP faces with their held items,
  the day, wonder cores, stamina, the run's worlds, zone 6's variant, the backpack, the tally, "A
  battle waits."); blank and smudged pages; the quill (a new game on an empty page; "Want to
  overwrite? The erased campaign will be marked as defeated." on a written one); the thought
  bubble's six world pages and the unlock rule (a world opens once its boss fell in an earlier game;
  DEBUG opens all but the Cloud Court); games begun in any open world, the home saved
  (`RunSaveData.HomeWorld`, absent = the Vanilla Kingdom); the SEED tag; the lamp's Endless
  darkness, the look only. `GameProgress` (`progress.json`) is the record that outlives runs; the
  slot delete came from the delete-save branch, which the owner set aside. At the merge: a Testing
  fight can no longer feed the record (`!IsSandbox` at `NoteBossDefeated`; `TestingCheck` asserts
  it, proved by a mutant), and the page check opens and closes the book on zone 5. Zone 6's
  "nothing to continue" still opens the old slot panel. New check: `Scenes/Dev/SaveBookCheck.tscn`.
  Docs: `40-QA.md`, `HANDOFF.md` §0, KNOWLEDGE v0.13.6; the session's own record is
  `Docs/_handoff/savebook.md`.
- **0.13.5** — **The title page, first playable.** The `build-the-new-main-page` session's branch
  (`claude/nervous-robinson-bcc8c3`, one unversioned commit on v0.13.3) merged on the owner's
  "Keep an eye on the sessions, and merge and push them once finished", with no conflict. The game
  opens on the continent and its six zones (`Scenes/Menu.tscn`, still the main scene, rebuilt;
  `Scripts/Menu/MainPage.cs`): hovering zones 1–5 crossfades that realm into colour through its own
  soft mask and lifts its protagonist into a bob; hovering zone 6 brings up the VOID king's smile and
  a spiral cursor (drawn in code, dark with a gold rim); zone 6 continues the save written last
  (`SaveGameService.LastWrittenSlot`), zone 5 opens the save slots, zones 1–4 do nothing; the icons
  bottom left (Settings; Map Creation in debug builds; Credits, Trophy and Dictionary say "not built
  yet") and Quit bottom right. The layers are in `Assets/Sprites/UI/MainPage/`. New check:
  `Scenes/Dev/MainPageCheck.tscn`; the audio check now presses `Chrome/Icons/CreditsButton`. Docs:
  `Docs/MainPage.gdd` §6, `40-QA.md`, `HANDOFF.md` §0, KNOWLEDGE v0.13.5; the session's own record
  is `Docs/_handoff/mainpage-build.md`.
- **0.13.4** — **Testing mode (DEBUG → TEST).** The `testing-mode` session's branch
  (`claude/upbeat-mccarthy-4d93f9`, 3 unversioned commits on v0.13.2) merged on the owner's
  "Yes, land it", with no conflict. Any fight set up freely — place, boss, map, rules, zone 6, a
  team of up to five with their state, backpack, day, foe level, seed — and played as the run's
  own fight through its handshake (`RunState.BeginTestFight` over `BuildAdventure`, extracted
  from `BeginAdventure` with no change in behaviour), never saved, back to the unchanged setup
  after every way out; presets and the last fight (the default; a run's too, in debug builds) in
  `user://testing/`. The run's save writer, deleter and exits refuse a sandbox run; the arena's
  only change is `AdventureContext.FoeLevel` (0 = the rule). New: `Scenes/Testing/`,
  `Scripts/Testing/`, `RunState.Sandbox.cs`, `TestingCheck` (89 checks). Docs:
  `Docs/TestingMode.gdd` (v1), `Docs/DEBUG_MODE.md` §12, `Docs/Instructions/40-QA.md`,
  `HANDOFF.md` §0, `CLAUDE.md` and `AGENTS.md` (the testing check in "Verify before committing"),
  KNOWLEDGE v0.13.4; the session's own record is `Docs/_handoff/testing-mode.md`.
- **0.13.3** — **The main page and the save book, as concepts.** The `mainpage-concept`
  session's branch (`claude/mainpage-concept-d266c2`, 12 unversioned commits on v0.13.1) merged
  on the owner's "main page and save page session completed its mission. Now push that part",
  with no conflict. No game code. From the owner's sketch and fourteen briefs: the title screen
  is a bird's-eye view of the continent, pale and cut apart by the void, with the five
  protagonists floating above their realms in colour and a blurred VOID king in a black typhoon
  at the centre (MP-D2), delivered as layers in `Docs/Art/MainPage/layers/` (the grey and the
  coloured continent, five fighter cut-outs with `layout.json`, the VOID king at rest and
  smiling, the quill cursor, six world pages); the save book SB-A (three cycling pages, one per
  slot; the quill starts or overwrites a game; the SEED tag; the lamp for an Endless darkness
  set aside for now). Testing has no icon: it lives under DEBUG mode. The design is the DRAFT
  `Docs/MainPage.gdd`; its §8 splits the build into detail sessions. Tools: `Tools/mainpage/`.
  Docs: `HANDOFF.md` §0, KNOWLEDGE v0.13.3 (Tripo tooling); the session's own record is
  `Docs/_handoff/mainpage.md`.
- **0.13.2** — **The Vanilla Kingdom's harbour town and castle sea wall, with live water.**
  Version 0.13's goal, in the owner's words: "import the remade map for vanilla kingdom, and
  update the map's art". The `vk-kit` session's branch (`claude/vk-concept-to-game-c45803`,
  22 unversioned commits on v0.12.26) merged into a branch cut from `main` at v0.13.1, with no
  conflict. **Engine:** `WaterFx` (`Scripts/MapCreation/Runtime/WaterFx.cs`) — four
  `canvas_item` shaders a tile asks for by its kind's `waterFx` prop (`TileProps.WaterFx`,
  `RealmTiles.Backdrop(..., waterFx)`): `sea` (the sky plate's sea drifts, cross-faded),
  `ripple` (reflections), `foam` (strips and splashes breathe), `mirror` (the near water
  mirrors the screen above its line). `MapVisualBuilder` hands every tile sprite to
  `WaterFx.Apply`; `MapContentCheck` runs `WaterFx.SelfTest`. **Maps:** `Maps/harbour_town.json`
  (`harbour_town_vk`, every band, the four goals: in the VK pool, so runs deal it) and
  `Maps/castle_sea_wall.json` (`castle_sea_wall_vk`, a boss arena, hardship 4: a second VK boss
  arena beside the beach's, kept on the owner's "Keep it"). **Tiles:** `VanillaKingdomTownTileSet`
  and `VanillaKingdomCastleTileSet` (the castle's 73 kinds include 22 sea-thing variants, each
  with its reflection), registered in `TileRegistry.cs`, art under
  `Assets/Sprites/Tiles/VanillaKingdom/`. **Tools:**
  each approved concept is separated into standard layers, one Tripo run per layer
  (`Tools/realm_art/vk_town.py`, `vk_castle.py`, `vk_variants.py`, `backdrop.py`,
  `parallax_demo.py`; `Tools/realm_maps/backdrops.py`, `build_harbour_map.py`,
  `build_castle_wall.py`); the method for every realm is `Docs/Art/RealmRepaintPipeline.md` §10.
  The realms' concept previews moved to `Docs/Art/Realms/<Realm>/`; the old watercolour beach
  ground is deleted; `/ArtOriginals/` (the full-size originals) is ignored. Open: the two demo
  pages lack the last art fixes, and the walls sealing both maps' ends are plain stone columns.
  Checks on the merged tree: import, build 0/0, map content 1306 (299 tile kinds), run 2134,
  boss 298. Docs: `HANDOFF.md` §0, `CLAUDE.md` and `AGENTS.md` (the pipeline in the read-first
  list), KNOWLEDGE v0.13.2; the session's own record is `Docs/_handoff/vk-kit.md`.
- **0.13.1** — **The run map opens on the torn pages.** At v0.13.0 the owner checked the map and
  found it was not in the paper-torn style they had picked for the overworld (OW-B, 2026-11-28).
  The pages view had been built in v0.11.4 as a third view, off by default, and the pick was
  recorded at v0.12.14 without changing the default. On the owner's "Yes, make it default"
  (2026-11-29) the map opens on the pages (`MapControllerPages.OpensOnPages`). The View button
  (a tool that release builds hide) cycles pages → atlas → schematic. The Map scene is made anew
  after every fight, shelter and event, so the island's model (150 – 250 ms to cut) is now kept
  between map scenes. It is cut again only for another graph or for one whose nodes or edges
  changed (`IslandModel`, keyed by the graph and its shape). `OverworldPageView.Build(PageModel)`
  builds a view over a model made earlier. Measured in the real renderer
  (`OverworldArtDemo --map`, whose sequence now starts on the pages and times a return): the
  first map of a run drew its first frame in 190 ms, a return to the map in 7 ms, the island
  reused. `RunWalkCheck` checks every return to the map in its walk: it opens on the pages
  and keeps the island. Docs: `MapGDD.md` §11 and §11a, `OverworldStyle.md` (status, §1, §8),
  `PICKS.md`, `50-ART-AUDIO.md`, `40-QA.md`, `HANDOFF.md`, KNOWLEDGE v0.13.1. Committed on
  `claude/game-prototype-completion-d9792d`, fast-forwarded to v0.13.0 first.
- **0.13.0** — **Foes, engine side of the Vanilla Kingdom redesign.** `Tools/foe_art/build_foes.py` now keeps
  every size in metres (`body_m`, `foot_m`, optional `width_m`) and reads `Units.PixelsPerMeter` out
  of `Units.cs`, so a change of the game's scale is `build_foes.py --scenes` and nothing else. A
  clip can rock the sprite (`rock=[(time, degrees)…]`, `smooth`): the tool writes a second track,
  `Sprite2D:rotation`, and stands the sprite's node on the ground line with the picture offset back
  up, so the foe turns about its own feet; every clip of a foe that rocks keys the turn, so a still
  clip (and the husk's `death`) stands it upright again. The crab's `patrol` rocks 7° and its
  `aggro` 9° to each side, once per pass of the walk — the owner's "when it walks it tilts left and
  right". One foe entry may write several scenes: **`BossCrab.tscn` is now written from the crab's
  entry** — the same sheet, clips and body — and `BossCrab.cs` scales the whole node by `SizeScale`
  (2) and its `ContactRange` and `HitRadius` by the same factor (the reach of its bite went 80 → 88
  px, the circle a blow must touch stays 52 px); the placeholder SVG and its red tint are gone from
  the boss. `SeagullFoe` chooses among `fly`, `aggro`, `telegraph`, `dash` (turned down the line it
  dives, in code) and `poop`; `PoopProjectile` hands a `SplatScene` to the `PoopHazard` it leaves,
  which lays that picture on the surface under its box and fades it out (`Hazard.HasOwnArt` keeps
  the tinted box from painting over it). None of the seagull or poop code shows anything until their
  scenes hold clips and art: with none, every call is a no-op and the placeholders look as before.
  `Docs/Art/StyleExploration/vkfoes/stage_foes.gd` stages the foes in the real Arena for captures
  (clip strips, states, the boss beside the crab, live, and a film mode for Godot's movie writer).
  **The Vanilla Kingdom's foes, redrawn and animated (2026-11-29).** The owner picked crab A1
  (facing right, turned, the near claw giant), seagull S2 (the bandana bully) and the white poop
  from two GPT Image 2.5 concept sheets, and moved animation to Rika. The crab's seven clips come
  from five Rika takes (`walk`, `aggro`, `jump` cut into jump/fall/land, `death`, `curl` played
  backwards as `spawn_burst`), the seagull's five from three (`fly`, also its `aggro`; `dive`, cut
  into telegraph and dash; `death`); the poop's falling drop and puddle are the concept sheet's own
  drawings. `build_foes.py` writes `CrabFoe.tscn`, `BossCrab.tscn` (the crab at twice the size),
  `SeagullFoe.tscn`, `Poop.tscn` and the new `PoopSplat.tscn` straight from the Rika clip sheets: a
  clip's keys name a Rika sheet and span (`rika:jump:0-6`), a jump's frames are re-seated on the
  body with an atlas margin (`align="core"`), and the crab's picture sits 0.15 m into the sand
  (`sink_m`; the owner saw it float). Sizes: crab 1.9 m wide, seagull 2.0 m; bodies and every rule
  unchanged. The pilot's crab sheet and the three placeholder SVGs are gone. `FOES.gdd` §3 and §4
  have the look and the clip table. Hand-off, with what is left: `Docs/_handoff/vk-foes.md`.
  **v0.13.0 is the milestone the owner asked for**
  ("Most sessions already completed their work. Now let's merge and push the version to 0.13"):
  with v0.12.29 (the mugshot sets) and v0.12.30 (the stun clip) it lands every finished session
  of the art line; only `vk-kit` (concepts into in-game pieces) is still out.
  `Tools/rika/ledger.jsonl` was the one conflict (two sessions had each added lines): both sides
  kept, in order of time. The merged tree: import and build clean; fighters' animators 240,
  content 1173 (199 tile kinds), boss 298, run 2039, realm 36, flow 100, recruit-and-shelter 418,
  feedback 251, VFX 1301, zone 6 115, audio 1108.
- **0.12.30** — **A stunned fighter plays its stun clip.** This was the owner's pick on 2026-11-29. Until now
  every stun froze a fighter's animation on the frame it showed, for up to a second. Now a fighter
  with a `stun` clip plays it from the end of the hit-stop to the end of the stun, if 0.3 s or more
  of the stun is left then (`StunClipMinSeconds`: three frames of a 10 fps loop; fewer read as a
  twitch). Some things still hold the frame as before: a hit-stop, a shorter stun (so a 0.1 s stun
  is the same jolt it was), and every stun of a fighter without the clip (PumpKing, Sifu Pangda,
  Cleopastar). Only the pose changed: a stunned fighter is still shoved and still cannot act.
  Pixolotl shows the flinch at once, then her dazed sway, then the recovery from the flinch (the
  sway was drawn from that frame). Pomegraknight's four-frame stun clip from Unity was ported as a
  one-shot; it now loops, and his idle follows it. A fighter killed in its loop is held on the
  frame, as one killed in a held stun was. Foes keep the frozen frame. `PixolotlAnimCheck` reads all
  of it on both fighters (111 → 146 checks). **PumpKing and Sifu Pangda play a stun loop.** The stun
  rule plays a fighter's `stun` clip, and these two had none, so every stun still froze them. Each
  now has a dazed loop made with Rika from its idle pose: one call each, 16 credits, on the owner's
  "Yes, 16 only". PumpKing staggers, knees buckling and shoulders slumping; his head, a sprite of
  its own, rides on his collar through it (`NeckSway`, measured on the sheet by the new
  `Tools/rika/addclip.py`), and blinks and tints with his body through a stun, which it did not
  before. His soul has no stun pose, so a stunned soul holds its frame. Sifu Pangda slumps and
  recovers. BOSS PumpKing gets the loop with the scene. `SpriteFit`, the size ratio of a sheet drawn
  at another body size, moved from Pixolotl to the base class. `PixolotlAnimCheck` reads all three
  (146 → 240 checks). Cleopastar, who has no AnimationPlayer, and the foes still hold their frame.
  Hand-off, with what is left: `Docs/_handoff/stun-clip.md`, `Docs/_handoff/stun-loops.md`.
  (Landed on the owner's "let's merge and push the version to 0.13"; build clean at this commit, every suite run on the tree of v0.13.0.)
- **0.12.29** — **Mugshot sets — a fighter's face follows its HP.** The HUD portrait shows the fighter's own face
  for the band its HP is in: six files per fighter,
  `Assets/Sprites/Protagonists/<Id>/UI/Mugshot_<band>.png` (`full`, `high`, `mid`, `low`,
  `critical`, `dead`), 256 × 256, one head in one frame. `Scripts/Data/MugshotTable.cs` (pure) owns
  the bands, their edges and the file names; `Scripts/UI/Mugshots.cs` finds and loads a face (with
  mipmaps) for the HUD, the Switch slot, the shelter's team board and the recruitment grid, which
  show the `high` face where there is no HP to read. A fighter without a set keeps its one old face,
  tinted; one with no art gets the generic mood faces. The sets are cut from one sheet per fighter
  by `Tools/protagonist_art/build_mugshots.py`, which finds the heads, gives each loose tear and
  sparkle to its head, lays every head over the first and writes the files and a sidecar.
  `FlowCheck` grew from 88 to 100 checks (the bands' edges; every fighter in every band; a set is
  six faces of one square size or none; the fallbacks).
  `Docs/Art/StyleExploration/mugshots/stage_bands.gd` captures a fighter's portrait at every band in
  the real arena. Where the sets live: `Docs/Instructions/50-ART-AUDIO.md` §4. Hand-off, with what
  is left: `Docs/_handoff/mugshots.md`. (Landed on the owner's "let's merge and push the version to 0.13"; build clean at this commit, every suite run on the tree of v0.13.0.)
- **0.12.28** — **The owner's three yeses, and the line pushed** (docs only). `vk-foes` and
  `mugshots` moved to Opus; the stun change started in its own session (`stun-clip`); `main` and
  `LocalTimeScale` fast-forwarded from v0.12.21 and pushed. House rule 3 answered: a standable
  top is lighter than what is around it, for now; the owner's idea of a palette that sets the
  battlefield apart from decoration and background is in `Docs/IDEAS.md`. `HANDOFF.md` §0.
- **0.12.27** — **The owner's picks, corrected from the review page** (docs only). The page's
  database held three picks the chat did not spell out: a stunned fighter **plays the stun clip**
  (v0.12.26's hand-off had read "fine" as "keep the frozen frame"), PumpKing shoved out of his
  prison is left as it is, and the full-size originals go to `fableland/ArtOriginals/`. The stun
  change for fighters is not started: it waits for the owner's word to start its session.
  `HANDOFF.md` §0.
- **0.12.26** — **The owner's picks of 2026-11-29, recorded** (docs only; no code, art or data).
  Crab A1, seagull S2, the white poop, and Rika to animate the foes; Pomegraknight's faces
  approved, so the other four fighters are drawn the same way; the four town and castle concepts
  approved, with the owner's doubt that the game can look the same, for which a new session on
  Opus (`vk-kit`) separates one concept into standardised pieces and shows it in the game beside
  the picture. `HANDOFF.md` §0 has the words, who was told what, and the usage figures (the
  weekly Fable limit at 91 %).
- **0.12.25** — **Pixolotl is animated** (the `rika-anim` session's hook-up, merged after the owner
  saw the pictures: "Pixolotl's looks good"). Her scene held one still; it now holds an
  AnimationPlayer with twelve clips, written from data (`Tools/rika/animators/pixolotl.json`) by
  `Tools/rika/animator.py` (`build`, `check`, `measure`, `film`). Idle, walk, jump, attack and dead
  are the clips Unity played, on its timings; `run` plays for as long as E lasts, as Unity's
  Sobrecarga did; the Rika clips add the flinch of a hit, the burst that opens E, the backflip
  held under Shift and a swim with a lead-in. Her sheets draw her at two sizes, so each clip keys
  a ratio (`SpriteFit`) to the one scale in the scene, and the smaller frames carry a margin that
  puts her where the older ones do. A hit shows the flinch at once and the game's stun rule holds
  it there; the stun loop is in the library and unused for that same rule. Her death clip plays
  (no fighter's did) and is shown undimmed. The base class gained one accessor (`Swimming`). New
  check `PixolotlAnimCheck` (111): the real body through every state, and the pictures
  (`Docs/Art/RikaAnimation/ingame_*`). `RikaAnimation.md` §7 and §8 say what plays when and what
  the next fighter needs. Six caveats (KNOWLEDGE v0.12.25). **Not done:** her animator was not
  looked at inside a real run and nobody has played it by hand; Pomegraknight's death clip still
  never plays; her route markers and debug ranges are drawn over her in play; the cyan tint of E
  covers `overcharge` and `run`; her bubbles are still circles. The merged tree: import and build
  clean; Pixolotl's animator 111, content 1173, boss 298, run 2039, realm 36, flow 88,
  recruit-and-shelter 418, feedback 251, VFX 1301, zone 6 115, audio 1108.
- **0.12.24** — **Rika animation, tried on Pixolotl** (the `rika-anim` session's branch, merged on
  the owner's "Yes, land both"; art, tools and docs — the session changed no script, scene or table).
  rika-ai.com (the owner's choice over GPT Image 2.5 for animation) turns one still and a line of
  text into a sprite sheet. `Tools/rika/` calls its API and does what the API leaves out: it sets
  the character on a measured key colour at the 256 px the service animates, keys the returned
  sheet, cuts it and writes a four-column sheet with a record beside it (`rika.py`, `sheet.py`,
  `jobs/pixolotl.json`, `ledger.jsonl`; `rika.py keycheck` proves the key is in no file git
  carries). Five clips Pixolotl's kit had no art for were made at 256 × 256 — `hurt`,
  `overcharge` (E), `stun`, `swim` and `rewind` (Shift), under
  `Assets/Sprites/Protagonists/Pixolotl/Pixo_<clip>/` — in eight calls, 64 credits of 206 (142
  left). Her bubble art was copied from the Unity project (`Pixolotl/Bubble/`). The service
  holds the character on every frame and returns to the pose when the end is pinned with a
  picture; it drifts without one, paints effects nobody asked for, and knows an action only by
  its everyday name. `Docs/Art/RikaAnimation.md` has the settings, the price and the verdict
  against the GPT Image 2.5 sheet method: use Rika to animate a character that already has a
  still. **None of her clips is played by the game yet** — `Scenes/Pixolotl.tscn` still shows one
  still and `PixolotlBubble.cs` still draws a circle; the owner has since told the session to
  hook the clips up, and that work is on its branch. Five caveats (KNOWLEDGE v0.12.24).
  **At this landing the boss check failed once in six runs** on a tree with no new code: its
  "black prison on foes" probe let the crab caught in the prison shove the standing PumpKing over
  the border (1 run in 120 when the probe runs alone), and then read the watcher finding him as a
  fault. The probe now holds him still, asks "in another world" on the tick and asserts that he
  stayed in (KNOWLEDGE v0.12.24): 120 of 120, and the check counts 298. The merged tree: import
  clean (the seven new sheets import, nothing under `_rika/` does), build clean; content 1173,
  boss 298 — the other eight suites last ran at v0.12.23, one commit below.
- **0.12.23** — **The world is 64 px per metre on a 1 m grid** (the owner's house rule for all nine
  worlds, 2026-11-28; the `scale-64` session's branch, merged on the owner's "Yes, land both").
  Nothing changed in metres or seconds. `Units.PixelsPerMeter` is 64; the world camera rests at
  `Units.ViewZoom` (0.5), so one screen is still 36 m × 20.25 m and the HUD and menus keep their
  size. Three kinds of pixel number exist now: metres (`Units.Px`), design pixels for the eye
  (`Units.ViewPx`: a stroke, a shake, a label), and plain HUD numbers. A map cell is 1 m
  (`MapGrid`): map format 3, with `MapGridUpgrade` bringing a format 1/2 document over as it
  loads — each 2 m cell becomes 2 × 2 cells; ground, fills and rule zones split into four tiles,
  every other tile keeps one anchor at twice the coordinates. Tile footprints doubled (markers are
  2 × 2, the box of a body); ground atlases painted on the 2 m cell keep their look through
  `autotileSpan` 2 (a map cell draws a quarter of an atlas cell; four that make a whole are drawn
  as one piece). Rule zones place on the lattice of their spawn table, so the cloud zones deal the
  clouds they always dealt. Typed pixel numbers in world code became metres (about 290, and 490 in
  six checks' stages); labels and the drawn Māra figure are laid out in design pixels and scaled;
  the effects layer is drawn in design pixels and meets the world in one place
  (`VfxDirector.WorldScale`). The map editor opens at the game's view and its grid limits doubled.
  `user://` is shared by every checkout, so this build saves maps to `user://maps_1m` and painted
  effect areas to `user://tile_effects_1m.json`, and only reads the older ones. `Tools/scale64/`
  holds the conversion as tools (maps, sidecars, scenes, typed numbers) with the recipe for landing
  a branch cut before the change; `Scenes/Dev/SceneShots.tscn` captures any scene at given physics
  ticks. **The picture is the same, not sharper:** the session compared captures before and after —
  all 180 map pictures identical to the pixel, a boss fight and the arena within 0.1 %, the shelter
  within 0.8 % (text smoothing). Art drawn at 32 px/m is enlarged 2× until it is repainted
  (`Docs/_handoff/scale-64.md` §5). Not done: ground art for a 1 m step, a 1 m plan in the map kit,
  the map editor driven by hand on the new grid. `CLAUDE.md`, `AGENTS.md` and KNOWLEDGE's
  Conventions state the new unit; seven caveats (KNOWLEDGE v0.12.23). The merged tree: build clean;
  content 1173 (199 tile kinds), boss 297, run 2039, realm 36, flow 88, recruit-and-shelter 418,
  feedback 251, VFX 1301, zone 6 115, audio 1108.
- **0.12.22** — **The art pilot joins the line** (a merge; no new game code). `main`'s v0.12.21 and
  the pilot's v0.12.16–17 (the Vanilla Kingdom's VK-B slice, the animated crab) are one tree on
  `claude/art-pilot-phase-1-8db562`; the version trio, this changelog and `KNOWLEDGE.md` keep both
  sides. The owner's answers to the pilot's seven questions are in `HANDOFF.md` §0 — look C with
  backgrounds separated for parallax, the crab redesigned, driftwood and turf ledges, the evening sky
  on the older seashore maps, **64 px per metre and a 1 m grid**, phase 2 with the run-map page, the
  old watercolour ground deleted — and are being built by five parallel sessions cut from this commit.
  `.secrets/` is ignored: API keys live in the main checkout's `.secrets/` (KNOWLEDGE v0.12.22).
  The merged tree: build clean; content 1172 (199 tile kinds), boss 297, run 2039, realm 36, flow 88,
  recruit-and-shelter 418, feedback 251, VFX 1298, zone 6 115.
- **0.12.21** — **The Black Prison is a sub-realm** (the realm build's steps 2 and 3; `Realms.gdd` §12, T50).
  - **The arena's spaces:** `ArenaRealmSpaces` (orchestration) builds every realm the fight's owners can
    open (`RealmTable.SourcesOf`: the battle party, the boss) from its map document before the countdown
    ends, up to two copies, 40 000 px apart above the battlefield, each with its own backdrop and far
    layers; `GameManager.SetupRealms`. The prison's patch is `Maps/Realms/kh_black_prison.json` (30 × 22
    cells, 296 tiles; `Tools/realm_maps/build_realm_patches.py`), never dealt as a fight.
  - **The view:** `RealmView` (presentation). Inside, the camera is held to the space's art
    (`RealmSpace.View`) and shows its far layers; outside, each open realm is a `RealmWindow` (a
    `SubViewport` on the shared world, zoom 1/ratio, a circle mask with a `lens` uniform; z
    `Realm.WindowZ`). Only layers that `FollowsCamera` are switched; the ground's art stays on.
  - **The prison on it:** `BlackPrison` opens the realm as it forms; the realm pulls in, silences his
    enemies and lets go. Gone: `PrisonVeil`, the slows, the sight cap, the houses and vines drawn over
    the fight. Pumpkins grow at random in the patch and fly at random; the recast's mouth is
    `PrisonMouth` at the patch's centre and his blink uses the new `RealmInstance.Admit` (from inside or
    outside). A body that turns up in a space is adopted (a Tab switch); one moved out by a respawn is
    let go where it is.
  - **Foes:** a player in another realm is absent. A foe drops them at once, and a blow does not turn
    it on them (`BaseFoe`).
  - **Checks:** boss 279 → 297 (the prison probes rewritten on the real patch: who goes in, silence
    only, the ratio as the slow, the recast from inside and outside, the camera and the window, the
    preloaded patches); realm 28 → 36 (adoption, `Admit`, a respawn let go); run 2031 → 2039 (every
    boss arena builds the prison before the fight). Fifteen mutants, each caught. KNOWLEDGE: aggro
    across realms, a blast from the anchor, a member moved out, every layer a `MapParallaxLayer`,
    the camera held to the art, waiting for process frames.
  - Screenshots in the real renderer (the window, the inside, the mouth, the blink) sent to the owner.
    Not yet: the window's far scenery, lenses, the realm sound, cues, the tsunami.
- **0.12.20** — **The realm core** (the realm build's step 2, first half; `Docs/Tech/T50-REALMS.md`).
  - `Scripts/Data/RealmTable.cs` (definitions; the Black Prison's registered for step 3) and
    `Scripts/Gameplay/Realms/`: `Realm` (which realm a body is in — by position, since spaces never
    overlap; `Open`; the filter), `RealmInstance` (the projection, in and out, graces, rides, close),
    `BodyPlacement` (the nearest open spot, generalised from PumpKing's blink).
  - Out over a border or at a ride's end a body is nudged **sideways** clear of the region, keeping its
    height; a way out past the map lands on its edge; objectives (`IRealmImmune`) never go in.
  - The realm filter where lookups ignore distance: foes' player lookup, a boss's senses, zone-6
    targeting, THE VOID's darkness (cast in its holder's realm). Kit hits are unchanged.
  - **Checks:** new `RealmCheck` (28); ten mutants, each caught. KNOWLEDGE: the ratio doubles height offsets.
  - Not yet: the arena's spaces from map documents and preloading, views, the window, sound, cues.
- **0.12.19** — **BOSS PumpKing casts his ultimate** (the realm build's step 1, `Realms.gdd` §13).
  - **The boss ring:** `BossDef.UltRingPerSecond` (10) and `UltRingPerDamage` (5), set on every boss by
    `BossSetup.ApplyRow`; `CharacterController.UltChargePerSecond` ticks it. A hit on the player now
    credits its attacker's ring at the attacker's own rate (bosses had never been credited for damage
    dealt). Players are unchanged: +1 dealt, +2 taken, nothing over time.
  - **His brain:** `recast` (the moment his prison forms), `black prison` (full ring: 5 m ahead of the
    player's movement, on a still player, at the player's height) and `close in` (walk into range).
  - **Checks:** boss 263 → 276 (`ProbeBossUlt`: the ring, a cast 5.0 m ahead of a walking player and a
    recast 0.15 s after it formed, closing in from 16 m to 7.3 m). Six mutants.
- **0.12.18** — **The realm system, designed with the owner** (docs only; v0.12.16–17 are the art pilot's
  commits, on its own branch until the owner approves its look). `Docs/Realms.gdd`: sub-realms opened by
  skills, bosses, items and weather, joined to the battlefield by (main anchor, sub anchor, name, ratio) —
  sizes may differ, anchors may move; anyone in scope goes in, the caster included; only protagonists and
  foes cross; nothing hits across in v1 (the owner asked for my call: symmetric, so fair, and bug-free);
  objectives stay outside; a window with lenses; the main scene heard twisted and muffled; the Black
  Prison (ratio 2, a 16 m border, only silence, random pumpkins), the tsunami into the Loong's Palace,
  BOSS PumpKing's ult (boss ring 1500, +10/s, +5 per damage). `Docs/Tech/T50-REALMS.md`: far-off spaces
  in the one physics world, the target filter, going in and out, views, the Elsewhere bus, preloading,
  the checks. TBD #79/#80/#87 settled, #88–#95 new.
- **0.12.17** — **The crab, drawn and animated — the first foe with real art** (same branch,
  same wait for the owner's yes). Two corrections from the owner on 2026-11-28 shaped it:
  **characters keep one house style in every world, foes included** — so the crab is chibi
  pixel art with an outline like the fighters, not gouache like its beach — and **the Vanilla
  Kingdom has three areas** (beach, towns, Vanilla City and its castle), which the style lock
  of v0.12.16 already binds.
  - **The sheet:** sixteen poses generated in the house style (GPT Image 2.5, 20 credits —
    the owner's **test image** for the look), cut and stood on one ground line by
    `Tools/foe_art/build_foes.py` at the fighters' own scale (0.2819: 60 px across on a
    44 × 44 body). `Assets/Sprites/Foes/Crab/crab_sheet.png` + `.json`.
  - **The scene is written by the tool** from a clip table: `patrol`, `aggro`, `jump`,
    `fall`, `land`, `spawn_burst`, `death` — one `AtlasTexture` per pose, every key naming its
    pose.
  - **`BaseFoe` gained the fighters' animation contract** (50-ART-AUDIO §2): `Anim`,
    `PlayAnim`, `UpdateAnimator`, the frame held through a stun and a hit-stop.
    `CrabFoe.UpdateAnimator` chooses the clip; no rule of FOES.gdd §3 changed.
  - **`FoeHusk`:** a dead foe is freed at once, so its `death` clip is played by a husk — its
    sprite and player on a bare node that fades. No collision, no group, no cue.
  - The seagull, its poop and the boss stand-in `BossCrab` still wear placeholders.
  - **Docs:** `Docs/Art/RealmRepaintPipeline.md` (the pipeline the other eight worlds follow:
    prompts, Tripo settings, harvest and fetch, processing, sizes, the ledger), FOES.gdd §3
    (the clip table), 50-ART-AUDIO §3, `StyleExploration/vkb/` (the generation record, the
    captures shown to the owner, the stage script that took them).
  - **Checks:** content 1172, boss 263, run 2031, feedback 251, flow 88, zone 6 115, VFX 1298
    — clean.
- **0.12.16** — **The Vanilla Kingdom's reference slice in VK-B** (art; phase 1 of the repaint's
  pilot, on its own branch `worktree-agent-a55a787814459bcfb`, waiting for the owner's yes
  before the rest). The beach in its picked direction — a mid-century gouache picture book —
  as the pieces one beach map needs.
  - **Both grounds are strip atlases and show in play** (they were seamless fills): pale sand
    and turf caps over a rim and a course of stone, on flat slate. `ground.sand` / `ground.grass`
    are `RealmTiles.Ground` entries now; ids, autotile groups and swatch file names are
    unchanged, so no map changed for them.
  - **Sun lounger, bench, bonfire, sun and the three clouds** repainted under their old file
    names and footprints, on pinned canvases, each with a `.tile.json` carrying its prompt.
  - **New tile `deco.vk_sky`**: the far sky and sea, one looping strip painted by code. The
    four beach band maps were regenerated with it and the canvas colour `#F4A89F`; only their
    canvas and far layers differ.
  - **The model paints, code cuts.** `Tools/realm_art/aikit.py` (key, cut, fit, slab → strip
    atlas, pose frames) and `beach.py` (the recipe); prompts in `vkb_prompts.json`; four sheets
    from Tripo Studio (GPT Image 2.5), 80 credits, all kept on the first roll except a crab
    in gouache — foes keep the house style (the owner, the same day; the crab is v0.12.17).
  - **The style lock** is `Docs/Art/BeachTileSet.md`: what a mark is, what is forbidden, the
    palette, a light cap on every walkable top, how a fighter still reads first, and how a
    wall and a roof are painted — binding for the kingdom's towns and Vanilla Castle, which
    are not drawn yet.
  - **Still the shipped watercolour:** palm tree, lifeguard tower, sand castle, caution sign,
    tsunami. A beach map shows both hands until phase 2.
  - **Checks:** content 1172 (199 tile kinds), boss 263, run 2031, feedback 251 — clean.
    KNOWLEDGE v0.12.16 has what the first in-engine shots taught (a body that repeats down a
    wall, a closed underside, a ringed sun behind a platform).
- **0.12.15** — **The Black Prison is 8 m** (the owner: 19.1 m was too big). `BlackPrison.RadiusM`
  is the owner's number; v0.12.13's rule (a slowed 10 m/s fighter walks out from the centre in the whole
  4 s) and its reference constants are gone, and TBD #86 with them. A 10 m/s fighter now walks out from
  the centre in 1.8 s; a level-1 crab (6.3 s) is still held all 4 s. Its 3 m heart is unchanged. The
  boss check's probes moved to fit (a crab 6 m in, the player 5 m in, the walk-out from 4 m).
  Also on the owner's word: `main` and `LocalTimeScale` fast-forwarded and pushed (the first push since
  v0.11.0).
- **0.12.14** — **The owner's style picks, recorded** (docs only). One direction per world, picked in
  the style gallery on 2026-11-28: VK-B, SL-A, BM-A, HC-C, TD-C, PL-A, KH-C, TF-B, CC-B, and OW-B for the
  overworld — `Docs/Art/StyleExploration/PICKS.md`, with where they depart from `REVIEW.md` (VK, TD, TF),
  the review's collision notes they meet, and what is still open before any repaint (grid and
  collision, who paints, 32 or 64 px/m, the pilot world). Pointers in the exploration README and
  review, `RealmStyleBible.md` §10 and its decisions log, `OverworldStyle.md`, `PumpKing.gdd` and
  HANDOFF. Nothing shipped is repainted.
- **0.12.13** — **The owner's answers on the Black Prison and the ult ring** (2026-11-28).
  - **The prison's size is a rule:** a slowed enemy walks out of it from the centre in exactly
    its 4 s. Measured against the standard fighter (10 m/s, a 0.9 m hit circle): **19.1 m**
    (`BlackPrison.RadiusM`), up from 3 m — wider than the view. Its **heart** keeps the old 3 m
    (his head's blast): the recast's blast, the mouth and where the pumpkins grow. The
    placeholder is redrawn in metres so it reads the same at any size (KNOWLEDGE v0.12.13).
  - **A prisoner does not see its border** (the owner: their whole map is another world). A
    prisoner's own view now hides the prison's drawing; the full replacement of the map waits
    for multiplayer (TBD #87).
  - **Silenced, no item:** F is refused with a toast and nothing is spent; passives go on
    (`ITEMS.gdd` §3.3).
  - **Each protagonist's ult ring is their own and survives the fight's end:**
    `ProtagonistState.UltCharge`, saved (older saves load empty), loaded when a body enters and
    written back on every way out — only into the record it came from (KNOWLEDGE v0.12.13).
  - The owner also confirmed: a recruit joins the team directly; the interact keys stay.
  - **Checks:** boss 265 (the rule, a crab 8 m in held but not blasted, `PrisonWalkOut` — a
    10 m/s fighter caught 10 m off walks out in 2.02 s, from the centre in 4.00 s); flow 88 (a
    silenced holder cannot use THE VOID); run 2031 (`WalkTheUltRings`: a switch, a won fight,
    the day's end, a save, a load, the next fight). Eight mutants, each caught. Every suite is
    clean.
- **0.12.12** — **THE VOID darkens a fight** — the last wonder-item behaviour (`ITEMS.gdd` §7.2).
  - Held, **F** starts its 2 days and casts `VoidBlindness` into the arena. For 10 s every
    hostile target — foes, objectives, a boss — has a sight cap of 0 under the cast's own source.
    This is the Black Prison's reaction: a capped foe drops the player at once, and a boss brain
    finds no one.
  - A foe that arrives in the dark is blinded as it comes.
  - The darkness lives in the arena, not on the body, so a Tab switch does not lift it. When it
    ends, or the arena goes, every cap it laid is cleared.
  - **Checks:** the flow check grows to 87 — a boss and two crabs, one arriving late, blind
    through a switch and seeing again after 10 s. Four mutants, all caught. Every suite is clean.
- **0.12.11** — **PumpKing's ultimate, the Black Prison (黑狱)** — the game's first ultimate (the
  owner's design, built in the `pumpking-ult` session, branch
  `claude/pumpking-black-prison-f31091` at `370d1cd`, merged here on the owner's "合并").
  Decisions it made are in `PumpKing.gdd`'s decisions log and HANDOFF §4.
  - **The prison** (Q, the full ring): a 3 m circle (his head's blast) where he aims, at most
    8 m away, after 1 s of warning that touches nobody.
    - **For 4 s**, every body of the other side inside it moves at half speed, jumps half as
      high, starts no skill (the basic attack still goes) and sees only one map cell (3 m).
    - **Pumpkins** of random size, one every 0.5 s, are flung out of it for 10–25 damage.
    - **The recast** (free, once): his big mouth opens at the centre, he blinks into it, and his
      head goes off at its biggest (3 m, 100 damage, no shove).
    - Placeholder art, every TODO(art) listed in `PumpKing.gdd`. From F5: debug page (key 4) →
      PumpKing → *Fill the ult ring (then Q)*.
  - **Crowd control is a reaction on `ICombatTarget`.** `SetMoveSpeedScale`,
    `SetJumpHeightScale`, `SetSilenced` and `SetSightLimit` / `ClearSightLimit` are on
    `CharacterController` and `BaseFoe`, each held by a named source; a Māra image takes them as
    nothing.
    - **Silence** shuts a fighter's Skill 1, Skill 2 and ult, and keeps a foe's skills from
      starting.
    - **The sight cap:** a capped foe drops the player at once, and a hit doesn't turn it. A
      boss brain (`BossSenses`) finds no target past the cap.
  - **Soul Form obeys `MoveSpeedScale`** — a prison and a zone-6 slowing seal both reach it now.
  - The controls card's ult line names the Black Prison.
  - **Checks:** the boss check 192 → 259; 33 mutants, each caught by name. Every suite is clean
    on the merge.
  - **New TBDs:** #79–#85 (`10-DESIGN.md` §6).
- **0.12.10** — **The plantation and the enchanting altar stand in the hub's room** (the last
  item screens; `ITEMS.gdd` §4.3, §7.1, `NODES.gdd` §5.0).
  - **The plantation** (two plots): its prompt says how the plots stand; its panel
    (`PlantationPanel`) shows each plot — empty, ripe in N days, ripe — and sows any plantable
    kind in the backpack or harvests a ripe plot, through `RunState.TryPlant` / `TryHarvest`.
  - **The enchanting altar:** open while a team member holds the Blessing of Shieldon, and
    saying so when not. Its panel (`EnchantPanel`) lists every owned item; Eternal and
    already-Possession items say why not. It asks once, then `RunState.TryEnchantPossession`
    spends the Blessing.
  - Both are behaviours in `ShelterStations` on the spots v0.12.9 reserved. Their panels open
    below the prompt and hold the walker until **Done**; the altar's list scrolls past seven.
    Drawn in code, TODO(art).
  - **Checks:** the recruit/shelter check grows to 418. It walks to each station with the keys
    and uses it: sow, four day ends, ripe, harvest four; closed altar, THE VOID refused, ask,
    enchant, closed again. The hub's station set now includes both. Every suite is clean.
- **0.12.9** — **Recruitment, and the shelter as a walkable room** (the owner's "做招募系统，然后给休息站做一个地图…
  把现在的按钮功能融合到地图里"; built in the `recruit-shelter` session, branch
  `claude/recruitment-shelter-map-4f6988` at `13f097d`, merged here with v0.12.8's items).
  Decisions it made for the owner are listed in HANDOFF §4 and written into the GDDs.
  - **Recruitment** (`NODES.gdd` §3.1, §4.5). A run starts with its home world's protagonist
    alone: Pomegraknight, fielded, with slots 2 and 3 empty. The prototype roster (all five
    from day one, in a team Pomegraknight was not in) is gone.
    - A realm's 4-1 recruits **that realm's own** protagonist, whichever boss kit holds it. The
      handshake carries `AdventureContext.RecruitId` (from `RunState.RecruitOf` and the world
      data) and `BossMission` pays it. The stand-in BOSS PumpKing beaten in Starland brings
      Cleopastar; HollowCastle, TheDeserted and the Palace of LOOING bring nobody.
    - Homes are world data (`WorldDef.HomeProtagonistId`).
    - A recruit takes the first empty team slot (else the bench) and joins at full HP with the
      Blessings the roster shares, once. The toast, the reward line and the day's summary say so.
    - Saves keep their roster: loading no longer tops a save up to five.
    - Debug page (key 4): *Recruit all five into this run* and *New runs start with all five*
      (also `FABLELAND_ROSTER=all`); the page now scrolls.
    - Team Build's locked faces say where each one can be recruited this run.
  - **The shelter is a room** (`NODES.gdd` §5.0). `Scenes/Shelter.tscn` is a walkable side-view
    room (root `Node2D`, UI in its `Ui` layer). The team's lead walks it on their own walk and
    jump, with the kit shut by `ShelterWalkControls`.
    - **E** (also W / ↑, the new `interact` action registered in `InputDefaults`) uses a
      **station**: the road (Back / Continue into the VOID), the team board (Team Build), the
      lantern (Finish the Day), the campfire (Rest), the whetstone (Sharpen Weapon), the anvil
      (Sharpen Armor).
    - Stations are data (`ShelterTable`: rows, and one room per world — the default for now)
      with behaviours (`ShelterStations`). A station with no behaviour is not built, so the
      plantation, the enchanting altar and the wanderer keep empty spots until their systems
      register one.
    - `ShelterController.Exits` stays the one rule for the ways out; the confirmations and "a
      Blessing ends the day" are unchanged.
    - All three kinds: Transportation Hub, Eidolon Shelter (no lantern), Last Shelter.
    - Everything is drawn in code; the TODO(art) list is in `NODES.gdd` §5.0.
  - **Fixed in passing:**
    - A spent Eidolon Shelter entered with no stamina was a dead end: its Back was enabled and
      did nothing.
    - An Eidolon Shelter's Back read "Continue into the VOID".
    - Every key on the pause menu's controls card and under the countdown read "… - Physical".
  - **Checks:** a new `Scenes/Run/RecruitShelterCheck.tscn` (398 checks, ~15 s; `-- --shots=dir`
    in a window saves pictures of each kind of shelter; 18 mutations, each caught). The run
    check expects each capital to recruit its realm's own and sets a party for the zone-6 walk:
    2019 with v0.12.8's phantom walk. Every suite is clean on the merge.
  - **New TBDs:** #69–#74 (`10-DESIGN.md` §6), and #75–#78 for v0.12.8's open item questions.
- **0.12.8** — **The wonder items live: all fourteen, each with a source** (audit Part 2 #19;
  the owner's "先实现道具"). Decisions the GDD left open are logged in `ITEMS.gdd` §9 (v0.12.8).
  - **One ledger** (`Scripts/Run/ItemLedger.cs`) holds what the items do to the run: perish
    clocks, enchantments, the hubs' plots, THE VOID's phantoms, the Weird Mushroom's days. Only
    `RunState`'s item verbs write it (`Scripts/Run/RunState.Items.cs`). It saves as an optional
    `RunSaveData.ItemLedger` — an older save loads an empty one, version still 4. The day end runs
    it in `PerishStep` (`RunState.RunItemDay`).
  - **Lifecycles:** a Weird Mushroom rots into A Rotten Mushroom after 2 day ends, held or not.
    Hubs have 2 plots (Rotten Mushroom → 4 mushrooms in 4 days; Wish → 2 Feathers, Seed → 2
    Bravery in 7). The Blessing of Shieldon enchants Possession onto another, non-Eternal item.
    A Possession item's passive now works on the body in play from wherever it lies.
  - **THE VOID:** every 4 days a phantom rises ≥3 roads away; each combat node you challenge
    draws every phantom a road nearer; a touch costs every fighter 25 % HP (the placeholder for
    its BOSS fight). Phantoms are drawn on the map, counted in its info line.
  - **Pixolotl's Feather:** a map button turns the day back to this morning (place, HP,
    stamina; not the day count, not what was won); the Feather becomes a Wish.
  - **The QiongFeng Claw:** a realm capital's first fall, the claw held in the team, pays every
    unconquered combat node of that realm its goal's reward, throws you to another realm's hub,
    cracks the realm down and faints. The Palace of LOOING's capital yields one.
  - **In combat (F):** DD crawls along the ground devouring each target once for 200, turns at
    walls, and must be walked into before you leave or it is set free (2-day cooldown; a core
    picked up heals 2 %). A Weird Mushroom eaten: +20 % max HP for good, and the next day one of
    −40 % max HP, swapped left/right, ×4 speed, ×4 jump, or +20 % more. Passives: the Feather
    and Wish ×0.8 gravity, the Blessing ×1.1 speed. Day cooldowns now gate combat skills.
  - **Sources:** five new events — a peddler (DD, the Blessing, a mushroom), a ring of
    mushrooms, a moon pool (the Feather), a black door (THE VOID + 25 cores), a claw in a
    riverbed — and the Palace of LOOING's capital (the Claw).
  - **Waiting on the parallel work:** the planting and enchanting screens (the shelter map),
    THE VOID's combat skill (foes' sight, with the PumpKing ult). Art placeholders are drawn in
    code and marked `TODO(art)` (DD, the phantoms).
  - **A resumed battle is the same challenge:** Continue after a battle's Save & Quit re-enters
    through `BeginAdventure`, which no longer steps the phantoms a second time (KNOWLEDGE v0.12.8).
  - **Checks:** the flow check grows to 82 (the item lifecycles on real runs; DD on a real
    stage; the passives and the mushroom's day on a real body); the run check to 2002 (a
    phantom walk through real scene changes: a challenge, a battle Save & Quit and Continue, a
    touch). Every new rule was broken once and caught (twelve mutants). Every suite is clean.
- **0.12.7** — **Two small rules from the audit's notes.**
  - **Collection's grace:** the ambient spawner stops when the grace begins. Its foes die
    (NODES §4.1), and the trickle no longer refills the field during it.
  - **Benched items:** a benched fighter's held item cools down at the bench rate, 1/(2n−2)
    (NODES §3.3). It did not cool at all off the field (audit Part 4 #12).
  - **Checks:** the run check (it plays Collection to its goal) and the flow check, both clean.
- **0.12.6** — **The shell, and the road between fights.** Audit v0.11.1 #4, #18 and #20.
  - **Settings (#20):** a real Settings screen in the pause menu and on the title. It has a
    slider for each comfort setting (shake, camera punch, flash, hit-stop, particles) and each
    of the four volumes; changes apply at once.
    - Saved in `settings.json` beside the save slots by `SettingsStore`, following
      `SaveGameService`'s redirection, so a check never touches the player's own file.
  - **The title** gets Settings and **Quit**.
  - **Death** holds a beat before RUN OVER: "You fell.", 1.2 s, the mission clock stopped.
  - **The map's mist** is on by default (MapGDD §8a).
  - **Debug tools (#4)** show only in a debug build. The editor's F5 keeps them; an exported
    release hides them:
    - the DBG button;
    - the map's seed box, dice, mist, render, view and fields toggles;
    - the title's Map Creation.
  - **Events (#18):** fifteen instead of three. The twelve new ones are stray pages of other
    storybooks: the hare and the tortoise, Goldilocks' bowls, stone soup, the fox's grapes, the
    emperor's tailor, the match girl, the Pied Piper, an old master, a wandering merchant, a
    crossroads smith, the golden goose and a hedge of thorns.
    - New verbs: a cost (`HurtParty`, never below 5 % HP), a price (`SpendCores`) and lasting
      `GrantAtk` / `GrantDef`.
    - **Wonder cores finally buy something** (TBD #11): items, healing and stats.
    - Every page keeps a free choice (`EventDefs.Validate`).
  - **The flow check** grows to 37 (settings round trip, the screen's sliders, the events).
- **0.12.5** — **The player is told what happens.** Audit v0.11.1 Part 2 #1, #2, #3 and #6.
  - **Controls (#1):**
    - The pause menu has a **Controls** card, read from the InputMap, so a rebinding shows up
      with no other change.
    - The arena's countdown names the essentials: attack, skills, item, switch, pause.
  - **Rewards (#2):**
    - A goal's toast names what it paid, for example "+10 wonder cores · FanChen's Heart ·
      +10 ATK", plus the capital's TwistedReality and a recruit who actually joined.
    - The day's notes now survive into the day-end summary. They were cleared before the
      summary read them, so "The capital yields TwistedReality" was never shown.
  - **Wonder cores (#3):** the map's info panel shows the count. A use for them is still a
    design question (TBD #11).
  - **The HUD (#6):**
    - The portrait is the fighter in play's own mugshot, flushing red as HP falls and grey when
      down.
    - The Switch slot shows all five fighters' faces. Cleopastar's slot used to vanish.
    - The magazine shows as pips under the portrait.
  - **The run-over screen** names the run's dark leader: "…stopped Māra's wheel" or "…faced
    the Unwritten".
  - **Checks:** the flow check now has 28, including the reward wording and every fighter's
    face.
- **0.12.4** — **Bugs that could end or stall a run, and kits back to their GDDs.** These are
  audit v0.11.1 Part 2 #11–#17, each reproduced and pinned by a new check,
  **`Scenes/Run/FlowCheck.tscn`** (25 checks, broken once each to prove it).
  - **#13:** a resolved mission's invincibility can no longer be undone by Pixolotl's Shift.
    `Invincible` is now held by named sources.
  - **#16:** an Eidolon Shelter whose crossing is spent or blocked opens Back to the map. It
    was a screen with every exit disabled.
  - **#12:** Yukai's Rope lets go at the wall it pulled you to. It could pull for ever.
  - **#17:** inside her own star, Cleopastar can run out of jumps, and her star jump fires as
    the GDD says. A kit volume no longer refills jumps.
  - **#14:**
    - Sifu Pangda's blows are melee to a held item, so The Forgotten Kashaya works for him.
    - Cleopastar's stars and PumpKing's head credit their thrower, so Pome's Bravery's
      omni-vamp hears them.
  - **#15, the Fire Tornado:**
    - The press after Blush is the tornado **instead of** Slash 1.
    - She spins in place for 2.5 s.
    - It no longer sets targets burning.
    - The v0.2.0 box (8 × 2.5 m) and push (2 m/s) are kept; the GDD now records them.
  - **#11, the seagull:**
    - Its puddle hits each body once, 30 damage. It was four hits a second.
    - It makes no contact hit while dashing, so the dash's 50 lands (TBD #39).
    - FOES §4 now records the deliberate v0.5.x changes: poop from level 1, contact damage,
      ATK 20, the dash aimed at the player.
  - **The Asura's flurry:** only its last arm shoves, so all three land. The boss check
    measures it.
- **0.12.3** — **Māra fights on his own kit, and his wheel turns.** `Docs/Mara.gdd` steps 1
  and 2, built as designed (the owner: build it, art as placeholders, write the prompts).
  - **The Wheel of Becoming** is his signature (`BossDef.Signature = "wheel"`), run by the boss
    mission whatever kit stands in.
    - It opens on Hell. Each realm rests 8 s (6 s below half HP), plus 1 s for every stack of
      that realm's poison in you. The Interval rests 6 s.
    - It skips every realm sealed in him. The §4.3 cycles come out exactly: 46/38/30/22/14 s,
      and it stands still at five sealed.
    - The realm in force puts its power on his body as modifiers keyed `zone6:wheel`:
      - the Interval: ×1.5 damage taken and a protagonist's poise;
      - Iron Throne: ×0.3 and no stagger;
      - Wrath: ×0.6;
      - Devour: a heal for each hit he lands, and shots swallowed at his front.
  - **The lock.**
    - His last 5 % falls only in the Interval.
    - The first time it holds, the Last Turn passes every unsealed realm, 0.9 s each, each
      with its arrival strike, and lands on the Interval.
    - Struck down there, the wheel stops. That is Liberation.
  - **The Tempter's Offering.** Below 30 % HP, once a fight, a bowl on the throne heals to full
    for one more stack of a poison, for that fight only.
  - **His kit** (`Mara.cs`):
    - Claw Rake;
    - the Noose of Craving, which yanks and bites;
    - the Hand of the Wheel;
    - the leap to the throne, with Heavy Halo and the Wilting Garland;
    - Wrath Fire, the Gorge and the Chain Hooks;
    - the Blind Charge, with two mirror images that copy his blows;
    - Doubt's mirrored false tells, the true one marked by the third eye's gaze.
  - **Retired:** the stand-in's −12 % HP and −10 damage per seal.
  - **New body hooks:** an HP floor and a hit filter, both keyed by source.
  - **Art:** placeholders drawn in code. The prompts are in **`Docs/Art/MaraArtPrompts.md`**,
    drafted by Opus for Fable to review before any credit is spent.
  - **Checks:** zone-6 115, boss 191, run 1 993, feedback 249. All clean.
- **0.12.2** — **Each zone-6 variant has its own dark leader, and Māra has a design.** The
  owner settled TBD #1: the dark leader is the final boss of the run's zone-6 variant — the
  Unwritten for the Void Frontier, a different one for Avīci. New **`Docs/Mara.gdd`** proposes
  Avīci's, Māra Pāpīyas, in full, for the owner's review. His signature is **the Wheel of
  Becoming**: the realm under his fangs rules the fight, five realms carry the five poisons'
  powers, and the human realm is the only interval (×1.5 damage taken). A gate won seals its
  realm so the wheel skips it; each stack of a poison in you holds its realm 1 s longer. His
  last 5 % falls only in the human realm, after a Last Turn gauntlet through every realm left
  unsealed. Also: his kit (Claw Rake, Noose of Craving, Hand of the Wheel), the arena, the
  nagtang look with notes on cultural care, music, on-screen text, first-pass numbers, a
  three-step build plan and six questions for the owner. `Zone6.gdd`, `FOES.gdd`, `NODES.gdd`,
  `MapGDD.md` and the TBD registry now point to it. Docs only; no code changed beyond the
  version.
- **0.12.1** — **The Ferryman and the Asura of Wrath fight with their own kits.** The first
  two zone-6 bosses off the stand-in (`Docs/Zone6.gdd` §4.1, §5.1), each a Foe-side fighter
  that is nobody's protagonist, on the keyed concept sprite, driven by its own rules. **The
  Ferryman** (the Void Frontier's first gate): Oar Sweep, a fan of obols that take 150 ult
  charge each, the Undertow that drags you 4 m/s toward his oar, and below half HP the Skiff
  Ram at 16 m/s. **The Asura of Wrath** (Avīci's 嗔 gate): a six-arm flurry, two floor waves of
  Wrath Fire you jump, a vajra that strikes going and coming back, and Rising Wrath — faster as
  it is hurt, enraged below half. The boss check measures each skill; the run check meets both
  on their gates and loses and wins there.
- **0.12.0** — **Zone 6 is a stage of its own, and realms have laws.** Design: `Docs/Zone6.gdd`
  (every number provisional, logged). **Realm laws:** a data row per world, applied to every
  fighter on both sides as source-keyed modifiers; the first is Wulin's **Qinggong (轻功)** — one
  more jump, each 0.75 as high (measured 8.3 m → 6.2 m twice) — shown as one line when a fight
  opens and listed on the HUD. **Zone 6 rotates:** each run's is one variant, drawn from the seed
  on its own stream (no seed's world moves). Its five LV5 nodes are the variant's five
  **mini-bosses** and its core the **final boss**; losing to a mini-boss **does not end the
  run** — the team returns with ≥ 25 % HP, the node stays unconquered, the variant's penalty is
  paid. **The Void Frontier (虚无边境):** gravity ×0.8 per win, ×1.1 per loss, on every fighter,
  foe and thrown thing; guardians the Ferryman, the Weigher of Hearts, Meng Po, Xolotl, Stingy
  Jack; the final boss **the Unwritten** sweeps an empty floor with the **Styx Tide** — a 5.5 m
  wave a jump clears in a 1.33 s window at ×0.5, 0.30 s at ×1, never at ×1.5. **Avīci
  (无间地狱):** the five poisons guard the gates; losing to one seals you (reload, damage taken,
  cooldowns, move speed, attack interval — stacks to 3, never cleansed); beating one seals a
  power in **Māra Pāpīyas**. Every zone-6 boss fields BOSS PumpKing's kit under its own row for
  now. Zone-6 arenas are drawn in each variant's look and announced as the variant
  (`void_frontier`, `avici`) at their drained lightness — effects and music treat both as the
  VOID (closes TBD #49's zone-6 half). Art direction confirmed by 22 concept images
  (`Docs/Art/StyleExploration/zone6/`): **cyanotype** for the Frontier, **Tibetan nagtang** for
  Avīci; two keyed boss sprites (Ferryman, Asura) for v0.12.1. New check `Zone6Check`; the run
  check plays both variants through; old saves (the owner's three) load. Debug page: variant,
  any zone-6 boss, gravity, seals; `FABLELAND_ZONE6`.
- **0.11.8** — **A hand-off for the next session.** Docs only. `HANDOFF.md` at the repo root replaces reading the previous session. It says where the work is: this branch; `main` at v0.11.0; the owner's editor on an old worktree; full-size concept originals only on disk. It gives one line per version from v0.11.1 to v0.11.7 with what to read before touching each, and what is not done in priority order with the `KNOWLEDGE.md` caveats to read for each. It also lists what waits on the owner and how to work on this machine (model routing, usage limits, Python, scratch `HOME`, integrating parallel branches). Nothing in the game changed.
- **0.11.7** — **The game has sound: an audio director, a synthesis toolkit, music for every
  world.** Design, the ten media, every rule and the budgets: `Docs/Audio.gdd`; research
  behind it: `Docs/Research/R1-audio-research.md`. **Nobody has heard it yet** — there are no
  audio assets and none could be acquired, so every sound and every piece of music is
  synthesised from data at load, and all of it was proved by measurement (a headless check)
  and by looking at spectrograms; the listening pass (`50-ART-AUDIO.md` §7) is owed.
  **What a player should notice:** everything makes a sound, and the sound belongs to a
  world. A jump, a landing, a hit, a death, a hazard are each one event and ten sounds —
  soft mallets and washes of air on the beach, pure tones in a huge hall in Starland, plucks
  that bend into pitch with a single echo in the Banboo Maze, struck iron in a cave in the
  Hollow Castle, hard-gated twang printed twice like a worn record in the Deserted, chimes
  under water in the Palace, scratched and hatched noise in the Kingdom of Horror, chip
  pulses on a 60 Hz tick in the Forgotten, a metallic tick around every note in Cloud Court,
  and sound with its top, its bits and its pitch taken away in the VOID. A character carries
  its home sound into every arena. Each world has its own music — key, tempo, metre, motif —
  whose layers come in as a fight heats up; a boss adds its own motif in its own world's
  sound; hits climb the realm's scale as a combo builds and a kill resolves it; stingers
  land on the beat. The menu, the map, shelters and events have music; the map's loses its
  top end as the VOID closes in. Pausing, going under water and low HP each change the mix.
  **The contract:** `AudioDirector` is a presentation autoload on the cue bus (T10 §4b) —
  no gameplay file names a sound. A sound is a row in `SfxTable` keyed (owner, action),
  resolved owner → class → `any`, written in the six primitives of a `Medium`. A file named
  after an event (`res://Assets/Audio/<event id>.wav`) replaces its recipe with no code
  change. New cues for the screens between fights (`Audio.gdd` §2): `flow`/`menu.enter`,
  `map.enter`, `map.travel`, `shelter.enter`, `event.enter`, `runover.enter`, `day.end`,
  `void.devour`, `mission.time`, `run.over` tagged `void_devoured`; `ui`/`hover`, `press`,
  `back`, `pause.open`, `pause.close` (`Scripts/UI/UiCues.cs` wires every button).
  **Budgets, measured:** 0 bytes on disk; 7.6 MB of PCM with a realm, its music, all five
  protagonists and the beach's foes loaded (budget 8); at most 40 voices; 0 bytes allocated
  per cue; 3.6 µs a cue, 1.2 µs a frame; synthesis on one worker thread (a realm's sounds in
  under 0.2 s, its music in about 0.1 s).
  **Verification:** `Scenes/Feedback/AudioCheck.tscn` — 1098 checks, about 20 s
  (`40-QA.md` §(2)), mutation-tested with twenty-six breakages (24 caught at once, the two
  survivors given assertions); `Scenes/Dev/AudioDump.tscn` + `Tools/audio/inspect.py` draw the sound;
  `Scenes/Dev/AudioAudition.tscn` is the page to listen with. `FABLELAND_AUDIO=trace` wakes
  the director in a headless run: the run check stays green with sound being made.
  **Not done:** the other four kits' own sounds (their abilities raise no cues yet);
  positional audio; an options screen; saving the volume settings; music as recorded stems.
  **Also archived here:** `Docs/Research/AUDIT-v0.11.1.md`, an audit of the GDDs against the
  code at v0.11.5 — a 161-row work order of gameplay moments for the effects and sound wiring
  of the other four kits, the foes, hazards, items and missions; the twenty gaps a player would
  hit; the TBD registry reviewed; seventeen number mismatches.
  *(Merged onto 0.11.6 from the audio branch's five commits after its own copy of the 0.11.2
  base, by cherry-pick, so 0.11.2–0.11.6 kept their text. From the hand-off: seven caveats in
  `KNOWLEDGE.md`; `AudioDirector` in `T10` §1 / §4b, `T40` §1 and the `T00` diagram; the new
  cue rows in `Feedback.gdd` §6.4; TBDs #56–#61, with its options-screen and provisional-media
  rows folded into #40 and #48 and its "Cloud Court has no world" row dropped as untrue since
  0.11.3; `Docs/Audio/sheets/` has a `.gdignore`. On the merged tree: `dotnet build` 0 / 0;
  AudioCheck 1098, VfxCheck 1298, FeedbackCheck 249, map content 1170, boss 109, run 1328; the
  run check with `FABLELAND_AUDIO=trace`: 996 cues, 0 without a sound, 527 voices, 129 stolen,
  0 refused, at most 17 at once, 100 played late and 38 dropped late while banks rendered;
  `AudioAudition.tscn` and `VfxGallery.tscn` start headless without script errors. Still
  open, untouched here: an arena's `arena.enter` names the map's world, not its realm, and a
  zone-6 arena reports its untreated lightness — TBD #49 and #50.)*
- **0.11.6** — **Effects: a VFX director that draws every cue in the art medium of whoever
  caused it.** Design, the ten media, every row and the budget: `Docs/VFX.gdd`. It was
  **looked at** — every archetype in every medium, and a staged fight on a mid-tone, a pale
  and a dark map, captured in the real renderer and iterated four times
  (`Docs/Art/Vfx/captures/`); **nobody has watched it move at play speed**.
  **What a player should notice:** Pomegraknight's slash is a ruby watercolour crescent that
  sits exactly on her cone (double on the third hit, orange with flame motes while she
  burns); hits throw a small juice splat and droplets, bigger by weight; Blush blooms; the
  Fire Tornado is two flame ribbons on its real box with a pulse per tick; seeds leave a fan
  and a pop where they die; PumpKing's head goes off in yellow scratches to its true radius.
  Every body has dust when it jumps and lands, a pop when it arrives, a burst when it dies,
  a loop while it burns, freezes, is trapped or stunned; a foe's tell is drawn on its real
  path; water splashes and leaves rustle; each realm has its own air. And each of those is
  drawn differently in each world — watercolour wash, flat poster planes, ink strokes, lit
  sparks and smoke, linocut stamps, gongbi line and graded fill, scratches out of black,
  pixels, gold-wired enamel, and the VOID's erasure.
  **The contract:** `VfxDirector` is a presentation autoload (one line in `project.godot`)
  that subscribes to `CueBus` and resolves each cue in `VfxTable` — owner → class → `any` —
  to a `VfxDef`: an **archetype** (20 of them) rendered by a **style** (one per medium, ten).
  A style is five primitives (mass, brush, hoop, chip, tone), a palette rule for dark, mid
  and pale canvases, a timing rule and its particle recipes. Gameplay files changed by two
  additive lines and one visual fix: `ba.swing` carries its cone (`CueShapes.Cone`),
  `arena.enter` carries the arena as its source, and the i-frame blink waits for the hit
  flash.
  **Cheap:** 72 pooled marks, 24 pooled emitters and 2 ambient emitters for the whole game,
  created once; a mark is one canvas command; 0 bytes allocated per cue, per frame and per
  draw; a three-priority budget that never drops a telegraph, a status or the player's own
  hurt. Measured in the staged fights: peak 13–19 marks, 9–13 emitters, 49–97 particles.
  **Verified:** `Scenes/Feedback/VfxCheck.tscn` (headless) and `Scenes/Dev/VfxGallery.tscn`
  (windowed, by eye); the feedback, map, boss and run checks unchanged.
  **Not done:** the four other kits' own effects (they get their home medium's generic
  ones), decals and trails, an options screen, audio — `Docs/VFX.gdd` §9.
  (Merged onto 0.11.5. The branch opened with v0.11.2 re-applied as a commit of its own —
  the same tree under another history — so a plain squash merge conflicted in eleven files
  over text both sides already shared. The six VFX commits were applied on their own
  instead, with no conflict; the result differs from the branch in exactly the files
  0.11.3–0.11.5 changed. On the merged tree: `dotnet build`, 0 errors/warnings; VFX check
  1298, feedback check 249, content check 1170, boss check 109, run check 1328;
  `VfxGallery.tscn` started headless loads and runs without a script error — headless
  draws nothing, so the effects were not looked at again here. **Two things the merge
  brought together that no one has looked at, and no check fails on:** a zone-6 fight
  (0.11.3) is drawn VOID-touched, at about half its backdrop's lightness, while
  `arena.enter` still reports the lightness from before the drain and the world whose map
  it wears — so effect palettes and the hit flash's dark-or-light choice are made for a
  lighter canvas than the one on screen; and the Cloud Court map announces `PL` since
  0.11.3, so its arena effects are gongbi and the enamel style (`CC`) is reached by no
  arena. Both are registered, TBD #49 and #50, and left for a decision. From the hand-off:
  the Tech paragraphs are in `T00-INDEX.md`, `T10` §1 / §4b and `T40` §1 / §3 / §4, the
  mutation list in `40-QA.md` §(2), the TBDs #48–#55; `Docs/Art/Vfx/captures/` has a
  `.gdignore`, and the check's two scripts got their `.uid` files.)
- **0.11.5** — **Style exploration and research, archived.** Documents and pictures only:
  **nothing here changes a shipped asset**, and no code changed. `Docs/Art/StyleExploration/`
  holds AI concept images made in Tripo Studio (GPT Image 2.5, Midjourney v8.2) for the
  owner to choose art directions from: **67 arena concepts over nine worlds and 11 overworld
  concepts** (`img/`, 78 previews; prompts in `README.md` / `prompts.json`, provenance in
  `manifest.json`), a render of what each world ships today for comparison (`ref/`, 9), the
  art-direction review with a recommendation per world (`REVIEW.md`, `review.json`), the
  pick gallery page (`index.html`, built by `Tools/style_exploration/build_gallery.py`; also
  published as a private artifact), and the 16 kit sheets the overworld page kits of 0.11.4
  were cut from (`kit/`). `Tools/style_exploration/fetch_tripo_images.py` is how the images
  were saved. `Docs/Research/` holds the two research digests behind the feedback / VFX
  and audio designs (`R2-vfx-feel-research.md`, `R1-audio-research.md`). **The full-size
  originals are not in git** (`_originals/`, 94 PNGs, 465 MB, git-ignored; they exist only
  as untracked files in the worktree that made them) — the 16 kit sheets among them are
  what `Tools/overworld_art/build_kits.py` reads, so the page kits cannot be rebuilt from a
  clone alone. To cut the weight the 78 previews in `img/` were re-encoded in place, names
  unchanged: longest side 1280 px (wide) or 900 px (square), progressive JPEG, quality 70 —
  25.3 MiB → 11.7 MiB (26.5 → 12.3 MB). Quality 80 came to 14.6 MiB; measured against the
  previews as made, 70 at this size keeps more than 80 at a smaller one. The fetch tool
  still writes 1600 / 1100 px at quality 86, so a re-run writes larger files. `ref/` and
  `kit/img/` are as made. A
  `.gdignore` keeps the folder out of Godot's import (KNOWLEDGE v0.11.4).
  (Verification: all 103 images decode; every file the gallery page and the two manifests
  name exists; `ref/`, `kit/img/` and the text files are byte-identical to the copies they
  came from; `dotnet build`, 0 errors/warnings; the map content check, 1170 — and the
  feedback, boss and run checks, 249 / 109 / 1328, as in 0.11.4.)
- **0.11.4** — **The overworld as torn storybook pages (a third map view; demo).** The
  owner's question: the main map is random, yet every region must keep its own style — how
  do we make art so any generated map *feels like a map* while each region keeps its style?
  The answer built here splits the picture in two. **What makes it a map is code**,
  identical on every run and computed from the generated shapes: a desk of sea-coloured
  paper, rows of cut-paper waves, ripple lines off the coast, the shallows, a compass rose,
  a thin frame — and the torn edge, deckle and shadow of every page, which
  `PaperCut.Tear` makes from *any* outline and a seed-derived stream. **What makes it a
  realm is a page kit**: one ground and nine map symbols in that world's medium, one of
  them the seat that stands at the LV4 city (`Assets/Sprites/Map/Overworld/<W>/`, 8 kits).
  So the island is five pages torn from five storybooks; the tears between them are the
  rivers (deep blue paper shows through); **the VOID is a hole burnt through all of them**,
  and a devoured city's field is charred paper — the page darkened so its medium ghosts
  through, cracked char over it, a bitten and glowing frontier where it meets living
  ground. Mist is tracing paper: it hides nodes and roads, not which book lies there.
  Cities are pins — a cream sticker in the node kind's shape (circle, diamond, triangle,
  square, ring) with an enamel head in the node's colour — roads are dotted ink, a Bridge
  of Eidolon is a violet thread; names are the game's own text on slips of paper, and no
  lettering is drawn into the art. **In the game** the map's View button now cycles *atlas
  → schematic → pages* (still opens on the atlas); under the tilted, rotated boss-up
  camera the pages turn and foreshorten while symbols and pins stay upright (captured flat
  and boss-up; heading-up is the same projection and was not photographed). **To look at it on any seed and
  any day:** `res://Scenes/Dev/OverworldArtDemo.tscn` (seed field, New seed, a day slider
  through the 45-day clock, pan / zoom, toggles for symbols, torn edges, mist, labels and
  the atlas side by side; `-- --shots=DIR [--map]` photographs it and quits). **The kits
  are AI-made placeholders** (GPT Image 2.5 in Tripo Studio, sixteen prompts from two
  templates — `Tools/overworld_art/kit_prompts.json`; `build_kits.py --prompts` prints
  them) processed by `Tools/overworld_art/build_kits.py`: a chroma-difference key that
  keeps the ink wash's mist soft, despill by palette, split, trim, a measured standing
  point per symbol, 8-bit palettes for eight of nine stamps. The shared furniture is drawn
  by code (`shared.py`). Deterministic — two runs give identical bytes. **Added weight:
  95 files, 5.09 MB.** Measured (dev Mac, Mobile renderer, 1600 × 900, MSAA 4×): 155 – 245 ms
  to build an island's pages once per generation (≈ 78 000 vertices, 44 – 56 symbols),
  2 – 7 ms per state change, and per frame two transforms and two modulates. The generator
  is untouched and draws the numbers it drew before (the view's streams are
  `seed + ":pages:…"`): the map content check (1062) and the run check (891) pass — counted
  on 0.11.1, where this was written; the merged tree's numbers are at the end — and the
  build is 0 warnings. Method, kit specification, recipe, placement rules, cost and
  weaknesses: **`Docs/Art/OverworldStyle.md`**; `MapGDD.md` §11a. Not done, by decision or
  for lack of one: the burn is redrawn between days, not animated; the Fields overlay is
  not drawn in this view; at the overview the tear is subtle on pale pages, so it reads
  "illustrated map" before "torn pages"; symbols are small because ~25 nodes a realm win;
  the ground is `ground.jpg` and eight of nine stamps are palette PNGs (the brief said
  PNG throughout — 1024 px PNG grounds are 15 MB); the kits are first results, unedited;
  the view asks for MSAA 2D ×4 while shown and has not been tried without it on a weak
  GPU; frame time was not captured. **Owner's calls:** whether pages becomes the default
  view; whether the kits are kept, regenerated or painted; whether the seat may cover its
  own approach roads to be larger.
  (Merged onto 0.11.3 — written from 0.11.1 — with no conflict; `MapGDD.md` and
  `50-ART-AUDIO.md` were touched by both and merged by git. On the merged tree:
  `dotnet build`, 0 errors/warnings; feedback check 249, content check 1170, boss check 109,
  run check 1328 — the same as 0.11.3, so nothing the checks watch moved; and
  `OverworldArtDemo.tscn` started headless loads without a script error and builds seed
  `STORYBK1` (56 symbols, 78 327 vertices). Headless draws nothing: the view itself was not
  looked at again here. `40-QA.md` §(2) gained the line on the demo's capture mode.)
- **0.11.3** — **Every shipped combat map can be reached by a run.** Two gaps were known
  after 0.11.1; a third turned up while closing them. Both decisions below are
  **provisional** — made on the owner's standing instruction to decide now and discuss
  rework later, and logged as such (`MapGDD.md` §10, style bible Decisions log, TBD #26 and
  #33). (1) **Cloud Court is the sky district of the Palace of LOOING.** The dragon's palace
  is under the sea (Loong's Nest); its court is above the clouds. A Palace node on **high
  ground** may be dealt `cloud_court_heavens` beside that world's two other high-ground
  candidates — one node in three, with today's maps — and a node on sea level or low ground
  never is. It is not a ninth world: the pool, every seed and every save are as they were.
  The map's tags changed in its generator (`build_maps.py`: world `CC` → `PL`, terrain `*` →
  `high-ground`) and it was regenerated; the other 40 generated maps came out
  byte-identical. The kit keeps its tile set (`pl`) and its medium, so the Palace is the one
  world with **two realm sets**: `TileSets.All` lists both under `PL`, the first being the
  world's primary realm, and `MapRealm.Of` says which of the two a map belongs to (what it
  is built from; for an empty map its canvas colour; else the primary). The map browser's
  chip and badge, the palette a map opens on and the palette's group titles ask it — before
  that, a `PL`-tagged Cloud Court map was filed under Loong's Nest. (2) **Zone 6 wears the
  worlds it has swallowed.** Until the VOID has maps of its own, each of its five LV5 nodes
  is dealt an authored map of one of **this run's five worlds**, matched to the node's
  mission, and the LV6 core one of their boss arenas — `CombatMapCatalog.SelectForVoid`. The
  world is drawn first (each of the five as likely as another, however many maps it ships),
  then the map, from a stream of its own (`seed:void-map:nodeId`): the same map every time
  the node is entered, and nothing taken from the streams that build the overworld, roll
  missions or run the arena. Band and hardship level are not consulted (the VOID has no
  altitude, and no map is authored for LV5 or LV6). The handshake carries
  `AdventureContext.VoidTouched`, and the arena draws the map **VOID-touched**: one shader —
  the project's first — keeps a picture's light and 22% of its colour and shades it toward
  violet, on the backdrop and every piece of the map's art and on nothing else. Fighters,
  foes, projectiles, pickups, hazard sprites, telegraphs and the HUD keep their colour. No
  new art. The legacy arena is left for a node nothing matches (none can, with the shipped
  maps) and for `Arena.tscn` run directly. Unchanged in zone 6: foe levels 7 and 8, timers,
  rewards, and the core's boss — still the stand-in crab, now staged on a perch of a boss
  arena. (3) **Found: Crownwave Colosseum (`seashore_5`) has been dealt by no node since
  0.11.0.** It is tagged LV4 without the `boss` goal; every outer LV4 node is a boss fight,
  and 0.11.0 gave VanillaKindom a boss arena, which is preferred. Zone 6 ignores the level
  tag, so a run reaches it there now, and only there — whether it should be retagged is the
  owner's (TBD #26's row says so). **Tried when this was merged, and reverted:** `boss`
  added to its goals, so that VanillaKindom's LV4 boss fight could be dealt it beside the
  beach boss arena. The content check passed with it (1171 checks; `reach` then counted all
  45 maps as dealt in an outer world), and so did the feedback and boss checks; the run
  check failed, 1 of 1337: `maps: seashore_5.json (Boss): a boss arena needs two perches
  (Level Goal markers); it has 1`. The map ships as it was — it needs a second perch
  authored within about 20 m of the first before it can serve a boss.
  **Checks.** *No orphan map* (content check): every shipped
  map must be dealt to some node a run can produce, asked through the run's own two
  selection rules; a map tagged for a world outside the pool **fails** — it used to be a
  printed note, which is how Cloud Court stayed unreachable for two versions. The run check
  pins what the pool of eight generates for eight seeds (recorded on 0.11.1, before any of
  this); asks what zone 6 is dealt for twelve seeds — the same map twice, the second time
  with the run's worlds listed in reverse, always a map of one of that run's five worlds for
  the node's mission; enters Cloud Court through a real run's own high-ground Palace node
  with nothing written onto it (seed `COURT3`, `PL-2-6`); walks all five LV5 nodes and the
  core of seed `WALKVOID` — each on an authored map of a run world, VOID-touched, its first
  foe out of the map's own nests, played to its goal, the core to victory; stands the crab
  on a perch of each of the eight boss arenas; and asks the engine whether the shader
  compiles. **Saves.** The format is unchanged — version 4, no new field — and a save made
  before this loads and plays. Which map a node opens is not saved; it is worked out from
  the seed and the node on entry, as it always was. So two things differ for a run already
  in progress: a save taken *inside* a zone-6 fight resumes that node (a fresh encounter, as
  before) on the authored map this build deals it, where the older build opened the legacy
  arena; and in the Palace of LOOING an uncompleted high-ground node may open a different
  map than it did yesterday, because it now draws one of three where it drew one of two —
  the same goes for a save taken inside such a fight. Nothing else moves. Not done, by
  decision or for lack of one: the VOID has no kit, medium or maps of its own (TBD #33) and
  its look is a drained picture and nothing more; the treatment was looked at in the real
  renderer on four arenas of one seed (Dungeon, Ghost Town twice, Beach) — not on all eight
  realms, not on Loong's Nest's sea, not on Cloud Court; the stand-in crab stands on perches
  built for PumpKing and nobody fought it there; no zone-6 fight was played by hand; and a
  local Edit Copy still beats a shipped map's tags — this Mac's `user://maps` has a copy of
  Cloud Court from 15 November tagged `PL` / every band, so here it is dealt on all three
  bands until that copy is deleted.
  (Verification: `dotnet build`, 0 errors/warnings; the map content check, 1170 checks, up
  from 1062; the boss check, 109, unchanged; the run check, 1328, up from 891 — logs clean
  but for the sixteen `Command or Control autoremapping` lines `project.godot` prints at
  every start; the two zone-6 `using legacy Arena` warnings are gone. Ten mutation runs,
  sources restored and rebuilt after each, the working tree compared byte for byte
  afterwards. Nine failed a check by name: Cloud Court put back on world `CC` (`orphan map`),
  tagged for every band, zone 6 honouring a hardship level, zone 6 drawing from the whole
  pool, its choice depending on the order of the worlds, a draw for it taken from the
  missions' stream at map generation (seven of the eight pinned seeds moved, and five of
  the six older ones — seed `DEBUG` moved in neither table), zone 6 dealt nothing as before,
  the treatment draining hazard sprites, the arena never applying it. The tenth — the
  shader replaced by nonsense — **survived**, 1327 of 1327: the walk counted which nodes
  carry the material, not whether it draws. The headless renderer does parse shaders, so the
  walk now asks (`VoidTreatment.ShaderCompiles()`), and the same breakage fails by name.
  Both map generators re-run: only `cloud_court_heavens.json` differs, by its three header
  lines. Every Godot run after the first import used a scratch `HOME`; the real `saves/` and
  `maps/` folders in `user://` were compared before and after: untouched.)
  (Merged onto 0.11.2 — written from 0.11.1 — with no conflict; `GameManager.cs` and
  `40-QA.md` were touched by both and merged by git, each side's part read back. On the
  merged tree: `dotnet build`, 0 errors/warnings; feedback check 249, content check 1170,
  boss check 109, run check 1328. Twelve open questions from 0.11.2's hit feedback were
  registered as TBD #36–#47 in `10-DESIGN.md` §6.)
- **0.11.2** — **Hit feedback has a foundation: a cue bus, hit-stop, and a feel director.**
  Design, the tier table, every rule and the full cue vocabulary: `Docs/Feedback.gdd`;
  research behind the numbers: `Docs/Research/R2-vfx-feel-research.md`. **Nobody has watched
  it yet** — every number was reasoned from the research and from pixels at 32 px/m and
  proved by a headless check, which proves mechanisms, not looks; the verify-by-eye pass
  (`50-ART-AUDIO.md` §6) is owed.
  **What a player should notice:** a hit that lands makes both fighters hold still for a
  few frames (a 15-damage slash: the victim 44 ms, Pomegraknight 31 ms; a 30-damage one
  68 ms; the player being hit at least 50 ms), the victim flashes as a white silhouette — ink
  on a pale arena — instead of going pink, the camera is kicked along the blow, and shake is
  now small for small hits and capped by the weight of the hit instead of a flat 0.35 each;
  heavy hits roll the view a hair and punch the zoom 2–4 %; a boss falling and the player
  going down are beats of their own. Foes no longer blink when struck.
  **The contract** (T10 §4b): gameplay raises cues on `CueBus` — `Emit`, `Start` / `Stop`,
  one `HitCue` per hit from the two hit intakes — keyed by two constant strings (owner,
  action), and never names an effect, a sound or a director. Directors are presentation
  autoloads that listen and look cues up in their own `CueTable` (owner → class → `any`);
  `FeelDirector` is the first, VFX and audio are next on the same bus with no gameplay edits.
  `HitInfo` gained feedback metadata damage math never reads (`.From(this, "ba", stage)`,
  `.FromRanged(owner, "s2.seed")`); both body classes are `IFeedbackBody` with a snake_case
  `FeedbackId`. **Hit-stop is gameplay** (it moves bodies in time): per body, never
  `Engine.TimeScale`; it holds motion and animation while **every clock keeps running and
  abilities are still read**, so no DPS, cooldown or check timing moved; victims are held by
  the intake, a melee attacker once per swing, a ranged hit never holds its owner, ticks hold
  nobody; stops take the max, re-arm after 0.10 s and are budgeted so a stream of hits holds
  a body about 15 % of the time at most; `FeedbackSettings.HitStop` scales it and 0 switches
  it off. Sifu Pangda's dive and PumpKing's Soul Form hold with the body; PumpKing's head
  and Cleopastar's star are exempt.
  **Cues raised** (Feedback.gdd §6): spawn, jump, land, death, respawn, heal, `hurt.tick`
  (hazard and DoT damage merged to one per kind per 0.35 s), ult.ready, switch.in / out, five
  status loops, a foe's aggro / evolve / telegraph loop, soft-volume enter / exit (once per
  sea, not per tile), hazard ticks by kind, and the arena's flow — arena.enter, the
  countdown, mission.start / success / fail, boss.intro / defeated, player.down, run.over.
  **Pomegraknight is wired in full as the reference kit**; the other four still hit as
  `any` (victims are held by damage, attackers are not) and Pixolotl and Sifu Pangda still
  shake the camera by hand until they are wired (`20-ENGINEERING.md` §4 has the recipe).
  The inline feedback is gone from the intakes, PumpKing's head and the hazards.
  **Photosensitivity limits hold whatever the settings** (WCAG 2.3.1 / Xbox XAG 118): no
  full-screen flash, no saturated red, six bodies flashing at once at most, three large
  flashes a second at most. Comfort settings exist (`FeedbackSettings`: shake, zoom punch,
  flash, hit-stop) but nothing writes or saves them yet.
  **Verified:** `dotnet build` clean; a new headless check,
  `res://Scenes/Feedback/FeedbackCheck.tscn` (249 checks, ~20 s, `40-QA.md`), on real
  bodies and through the real Arena, mutation-tested (44 deliberate breakages, each failing
  by name — three of them only after the check was tightened); raising 14 000 cues with the
  director acting on each allocates 0 bytes. The three existing checks stay green (content 1062, boss
  109, run 891) with hit-stop on; **one boss-check line changed**: its poise probe read a
  boss's velocity the tick after a hit, and now waits out the stop first — same bound.
  **Fixed on the way:** a Pome seed that touched two bodies in one physics frame resolved
  twice (`QueueFree` is deferred; the check counted 25 endings for 24 seeds). **Noted, not
  changed:** a dashing seagull usually lands its contact hit a tick before its dash hit and
  the i-frames eat the dash. **Deferred:** world slow-motion, the boss-kill freeze, holding a
  killed foe on its flash frame, sprite shake and squash, particles, audio, rumble, pooled
  damage numbers, the options screen. **Provisional, not confirmed by the owner:**
  Cleopastar's effect style follows Starland and Sifu Pangda's the Banboo Maze. Eight
  caveats in `KNOWLEDGE.md` (v0.11.2), among them: never launch Godot from the Anaconda
  python — an x86_64 parent starts it under Rosetta and the checks hang.
- **0.11.1** — **A fighter swims in every soft volume.** *(This is the 0.10.10 work: written
  in another session's worktree from 0.10.9, never committed on its own, and merged here
  onto 0.11.0. What the merge had to change is at the end of the entry.)* The owner's rule:
  inside a soft volume the player moves freely, as if in space, and gravity stays as a drop
  — velocity is the fighter's own swimming plus the drop. **Up / Down (`W` / `S`, `↑` / `↓`)
  now steer exactly as Left / Right do** inside any soft volume — sea, swamp, bamboo, pine,
  cloud, vines, chains, fog — and gravity there is replaced by the volume's drop: its
  `SinkSpeed` in water, a tenth of top speed elsewhere. Measured on the real character: in
  the sea 5.5 m/s across while sinking 3, **up 2.5 m/s, down 8.5 m/s**; in the swamp up
  2 m/s; in a bamboo a fighter floats down at 1 m/s and climbs at 8.6. **Jumping inside a
  volume stays**: Space is a stroke wherever the fighter is (3 m in the sea, 5.9 m in a
  bamboo), as often as the universal 0.3 s jump cooldown allows, on top of the swimming —
  so a player chooses between holding Up and jumping. With that cooldown tapping is the
  faster way up: 10 m/s against 2.5 in the sea, 19.4 against 8.6 in a bamboo (10.7 with
  both in the sea). From a surface a jump clears the sea by 2.1 m, the swamp by 1.0 m, a
  bamboo's top by 5.1 m. Up stops pushing once the head is out, so a swimmer rests with its
  head at the surface. This replaces v0.10.9's dive (Down *replaced* the sink). **Foes do
  not swim** — they fall through foliage, slowed, and sink in water, as before — and
  Cleopastar's star keeps its own rule (`SoftVolume.Swimmable` off). `move_up` is
  registered by the game (`InputDefaults.cs`), not in `project.godot`. **Fixed:** a stream
  laid as several tiles (a bubble column, a waterfall) pushed twice as hard where a body
  crossed a joint — 11 m/s in a 4 m/s column; an identical carry now counts once.
  **Retuned:** kelp 0.3 → 0.4 (in the sea its swimming speed exactly cancelled the sink, so
  nobody could swim up through it). Engine: `SoftVolumeSet.SwimVertical` / `Swim` /
  `Covers` / `PredictSwimSpeed`; the passive rule (`Resist`) is unchanged to the digit. The
  content check asks every medium in the registry whether it can be swum up in, and the
  probe measures swimming on both axes, a jump inside a volume and that its cooldown holds
  there, tapping Jump against holding Up, resting at and leaving a surface, the joint of
  two stacked tiles, a foe, kelp in the sea, and getting out of the shipped canals.
  **What merging it onto 0.11.0 changed.** (1) *Swimming takes sides.* The work read
  `Input` for Up and Down inside `CharacterController`; since 0.10.11 a BOSS is that class
  on a brain's pad, so as written the player's W and S swam the boss — and the three-way
  merge was clean at those lines. Both reads go through `Controls`
  (`ControlAction.MoveUp` / `MoveDown`); `PlayerControls`, the one reader of the InputMap,
  now registers `move_up` itself and lost its guard for a missing action. So **a boss
  swims too, on its own pad** — BOSS PumpKing 1.4 m/s up and 7.4 down in the sea — and
  "foes do not swim" means `BaseFoe`. No rule of his brain uses it: in a volume he walks,
  jumps and floats (TBD #34). The boss check has a stage for it — one sea, the player and
  a boss in it; each side's Up and Down must swim that side and leave the other sinking at
  the drop. (2) *A 0.11.0 map broke a swimming rule.* The Forgotten City low-ground canal
  was authored for the old water, its banks 2 m over the surface, left by "a second jump";
  a jump at the surface of swamp water clears 1 m. Tapping Jump still got out (0.75 s,
  measured); swimming to the bank and jumping did not. The canal is now flush with its
  banks — `Maps/forgotten_low_ground.json` regenerated, its pit one row shallower — and
  the probe swims out of every listed pool and refuses a shipped map with swamp water that
  is not listed (`ShippedPools`). (3) *Bookkeeping.* The swimming work's TBD #28 and #29
  collided with 0.11.0's and are **#34 and #35**; its "v0.10.10" tags read v0.11.1 in the
  docs and code, the first version of this line that swims. Nothing was taken from its
  `project.godot`: that diff is an editor re-save (feature list, section order, event
  fields) and the feature needs none of it. Not done, by decision or for lack of one: the
  numbers are measured, not balanced (TBD #27, #35) — 48 m of sea is 19 s up and 6 s down
  by holding a direction, and foliage practically holds a fighter (drop 1 m/s); **they are
  a 10 m/s fighter's** — by the model PumpKing (8 m/s) rises 1.4 m/s in the sea and 0.2
  through kelp there, Sifu Pangda (6.5) 0.6 and sinks in that kelp, and a PumpKing slowed
  to 4.8 m/s by three pumps sinks while holding Up; a jump stroke still climbs for all of
  them, and the "can be swum up in" check asks only the 10 m/s fighter; a boss's legs do
  not swim; whether foes should float; no real fight was played, and routes in the older
  maps were not re-walked.
  (Verification: `dotnet build`, 0 errors/warnings; the map content check, 1062
  checks; the boss check, 109 (13 of them the new stage); the run check, 891 — logs clean but for the two
  expected zone-6 lines and sixteen `Command or Control autoremapping` lines that
  `project.godot` already printed at every start before this change. Seven mutation runs
  for the merge, each failing a check by name, sources restored and rebuilt after each:
  both swim reads put back on `Input` — four boss-check lines, while the content check
  stayed green, which is why the stage exists — each read alone, swimming made
  Player-side only, `move_up` no longer registered (again invisible to the content check,
  whose probe registers what it presses), the 0.11.0 canal put back, and its pool left
  off the list. Both map generators re-run: the 40 maps they write are byte-identical but
  for the canal's, which was looked at in the offline preview only. The swimming work's
  own fifteen mutation runs were made next door on 0.10.9 and were not repeated here.
  The real `saves/` and `maps/` folders in `user://` were compared before and after: untouched.)
- **0.11.0** — **The realm pool is arranged: eight worlds, a map for every altitude band and
  a boss in each.** *(Committed together with 0.10.11, below, which had not been committed on
  its own.)* **How many worlds there are:** six were in the overworld pool (SL, HC, VK, TD,
  PL, BM); two more had a full combat realm — art, tile kit, maps — that no run could reach
  (the Kingdom of Horror, The Forgotten); one kit has no world (Cloud Court). **The pool is now
  the eight worlds whose realm is built**: KH and TF joined, in danger red and canal jade on
  the map. A run still draws five, home first. **Every pool world ships its own set of maps**:
  one authored for sea level, one for low ground, one for high ground, and a boss arena — 31
  new maps (`Maps/<realm>_sea_level` / `_low_ground` / `_high_ground` / `_boss_arena`),
  generated by `Tools/realm_maps/build_band_maps.py` from one data row per realm and four
  shapes. They are **plain test maps, as asked** ("very easy for now, just so when we're
  testing we have a valid map to enter"): a flat field with ledges; a basin holding what the
  realm keeps in its low places (a lava pool under a catwalk, a canal, mist and bamboo, kelp
  and a bubble lift…); a mesa of three terraces — the Dark Wood's climbed by its slope; and
  an arena with a tower and a ledge for the boss's two perches. The showcase maps are
  untouched and still serve every band. **PumpKing is every realm's boss for now**
  (`BossTable.StandIn`): each 4-1 fields him on that realm's boss arena — his own castle in
  the Kingdom of Horror — until a realm gets a row of its own; he recruits once and after
  that just falls. **The boss's attributes were examined against the foe design** (`FOES.gdd`
  §8.2, a table): HP and damage follow the day exactly — **600 / 720 / 900 / 1200 / 1800 /
  1800 HP** and ×0.60 / 0.72 / 0.90 / 0.90 / 0.90 / 1.20 damage on the six day bands, read
  from the boss and from its bar inside real runs — and nothing of the player's own PumpKing
  leaks into him. Two foe rules do *not* apply to a boss, on purpose, and are the owner's to
  decide (TBD #31): the day's speed multiplier, and the 25-second evolution (+1 level and a
  30% heal — up to +540 HP into a fight whose timer is permadeath; the old crab stand-in did
  evolve). **Old saves keep their worlds.** A save stores the seed, not the map, and the
  seed's shuffle is over the pool — so growing the pool would have moved every saved run to
  other realms. A run now records the pool it was generated from (save version 4), and a save
  from before is given the six worlds of its day: the three real slots on the dev machine
  were tested as copies and each wakes up on its own map, standing where it was. New runs do
  draw different realms for the same seed than before; that is the cost of growing the pool,
  paid once (`WorldDef.Pool` is append-only from here). **A run check** —
  `Scenes/Run/RunWalkCheck.tscn` — plays real runs headless: enters all 45 shipped maps,
  walks every world (each altitude band, a hub, an event, the capital on its own day band),
  ends days, and finishes a run in zone 6; it works in a scratch save folder and deals
  shipped maps only (`SaveGameService.DirectoryOverride`, `FABLELAND_SAVE_DIR`,
  `CombatMapCatalog.UserMapsEnabled`). The content check now requires each pool world's own
  map per band and a boss arena. Not done, by decision or for lack of one: the band maps and
  seven boss arenas are test maps, not designs (TBD #32) — outside the Dark Wood there is no
  slope, so his head has no hill to run; the other seven realms' own bosses do not exist
  (TBD #2); zone 6 still opens the legacy arena (TBD #33); whether PumpKing and Pixolotl
  become starters in their worlds is open (TBD #20, #24); the swimming work (0.10.10) was
  still in its own worktree when this was committed — it is merged in **0.11.1**, above, with
  its `Input` reads routed through `Controls`; no person has played any of this.
  (Verification: `dotnet build`, 0 errors/warnings; the run check, 891 checks in 41 s; the
  boss check, 96; the map content check, 939 — each twice on the final code, logs clean but
  for the two expected zone-6 lines; twelve mutation runs for this change, every one failing
  a check by name — after one runner bug was found in them: it did not rebuild after
  restoring a source file, so two data mutations first ran against the previous mutation's
  assembly; every showcase map regenerating byte-identical; the overworld photographed with
  both new worlds; twelve of the new arenas photographed in the engine, where five art-less
  beach tiles showed up as flat squares and were replaced; and two boss fights photographed
  inside real runs — The Forgotten on day 11, bar reading 720 / 720, and the Kingdom of
  Horror on day 36, 1800 / 1800.)
- **0.10.11** — **Boss fights: PumpKing, on his castle's balcony, bowling his head down a
  slope.** *(0.10.10 was taken by the swimming work, then uncommitted in another worktree;
  it reached this line as 0.11.1 — see the end of this entry.)*
  At a realm's 4-1 its protagonist is the BOSS, and beating it recruits it. **A boss is the
  protagonist's own class on the other side** — `BossPumpKing : PumpKing` — so it fights with
  the kit the player will recruit; what differs (HP, damage, poise, magazine, cooldowns, a
  held item) is one row in the new `BossTable`. To make that possible every fighter now has a
  **side** and attacks ask who is hostile to theirs (`CombatSide`, `ICombatTarget`,
  `CombatTargets` — all five kits, their projectiles and the item skills were moved onto it),
  and kits read their input from **`Controls`** instead of the keyboard, so a brain can press
  the same buttons. The brain is **rule-based**, as asked: per boss a priority list of "when
  this, do that" for his legs and one for his hands, decided every 0.15 s through a virtual
  pad (`BossBrain`, `BossRuleSet`); anything else that can fill the pad can replace it later.
  BOSS PumpKing holds his perch, pumps more shell the farther you are, bowls, sets his head
  off beside you (or calls it back when it has passed you), and when you have been in his
  face for 1.2 s leaves in Soul Form for his other perch. **His arena takes his side**:
  `Maps/horror_pumpkings_castle.json` — a strip of wood, one unbroken slope 36 m along and
  18 m up, the forecourt, the gate (shut), the balcony he comes out onto, the keep. On level
  ground his head carries 7.7 m and goes off; on the slope it does not stop, and from the
  balcony his first head runs 51 m to a player at the foot. The map format gained a `boss`
  goal (dealt to a world's LV4 Boss mission before its other maps, never to anything else)
  and the map's Level Goal markers are the boss's perches. **Slopes are new terrain**: a
  slope block is a Ground tile whose top is a ramp (`ground.kh_slope`, one cell up in two
  along, `RealmTiles.Slope`), a fighter keeps its feet on one (`Units.FloorSnapPx`), climbs
  it at 8 m/s where it runs 10, and comes down at 10. Seven new Dark Wood sprites: the slope,
  a balcony and its balustrade, the gate, the lit balcony door, battlements, a pennant.
  **Fixed on the way:** PumpKing's head never rolled — a head resting on a floor lost 15% of
  its speed every physics tick and stopped within 0.7 m (it now bounces *or* rolls: 6 m at
  the friction his GDD always gave, capped at 6 m/s across even downhill, and it keeps
  rolling over a change of slope); and Pixolotl's bubble pool was 18 bubbles that never
  entered the tree whenever she was the body authored in the Arena scene (`AddChild` to a
  busy parent from `_Ready`), so her attack fired nothing there. `RunState.GrantProtagonist`
  no longer adds a protagonist twice. Debug: key 4's page ends with **Boss fights** (from the
  title screen), `Scenes/Bosses/PumpKingBossFight.tscn` runs with F6, the Arena has
  `DebugMission` / `DebugNodeLevel` / `DebugBossId` knobs, and with debug on the mission line
  shows what the brain is doing. Not done, by decision or for lack of one: **the Kingdom of
  Horror is still not in the overworld pool**, so a run cannot reach this fight — it is wired
  (`AdventureContext.BossId`) for the day it is; every `BossTable` number and every rule
  threshold is a first pass (the owner postponed boss design); the other four kits'
  projectiles still fight for the player only (`NOTE(boss)`); the prototype roster already
  owns PumpKing, so recruiting him changes nothing yet; he wears a placeholder red mark
  because a headless black coat vanishes against black stone; no human has played the fight.
  (Verification: `dotnet build`, 0 errors/warnings; the new headless boss check — 92 checks:
  pad and scheduler logic, sides, the head on flat and slope, a fighter on the slope, each of
  his rules in the one situation it exists for, and the whole fight through the real Arena on
  the dealt map — passing on every one of a dozen runs; twenty-nine mutation runs against the
  final check, twenty-eight failing it by name and one shown to change no behaviour — the
  first round had broken only two of his seven rules, and breaking the other five found two
  ("hold perch", "call back") that nothing checked and that nobody had yet watched working
  (both do) and a third caught only by accident, so each rule now has a stage of its own;
  the map content check, 500 checks, water numbers unchanged; every painter and
  every map regenerated with only the new files differing; the fight driven end to end in
  the real renderer from the title screen through the debug page — staged, climbed, the
  balcony reached, Soul Form flown to the limb — and its frames reviewed, which is where a
  balcony the same tone as the wall behind it and a balustrade hiding the boss's legs were
  found and fixed; Menu, Arena and the boss scene booting headless with no new errors.)
  **0.10.10** was, at the time, an uncommitted change in another session's worktree
  (`game-map-editor-ui-b1ced6`: a fighter swims in every soft volume). It touched
  `CharacterController._PhysicsProcess` too, reading `Input` directly for Up and Down; the
  note left here said that when the two met those reads had to go through `Controls`
  (`ControlAction.MoveUp` / `MoveDown`) or the player's keys would swim the boss. They met in
  **0.11.1**, which did exactly that and has a check for it — `KNOWLEDGE.md` has the caveat.
- **0.10.9** — **Three new realms, Wulin repainted as ink painting, and water.**
  *Wulin (Banboo Maze)* is repainted as freehand ink (写意): calligraphic strokes that swell
  and taper, splashed wet ink, and most of the sheet left bare (留白), in black, white, cyan
  and ink green with no warm colour. The background is now a painting with a subject — one
  towering peak with pines, a slender second, a thread of far waterfall, a village in mist, a
  boat — instead of a wall of bamboo; the moon is unpainted paper and the inscription 山水 is
  brush-written. New pieces: a stone bridge, a climbable pine, and a **waterfall** that
  carries whoever enters it down at 14 m/s and cannot be climbed, so the head of the fall is
  worth holding. *Loong's Nest (龙宫)* is the Palace of LOOING's realm: a palace under the
  sea in gongbi (fine line, graded purple / cyan / blue), set `ln`, 17 tiles, map "The Sunken
  Court". The whole map is water, with hidden currents that drag a swimmer toward urchin
  beds and bubble columns that lift. *The Dark Wood* is the Kingdom of Horror (PumpKing's
  home) in scratchboard — blue, red, yellow; set `kh`, 18 tiles, map "The Hanging Wood":
  bramble, fog, bear traps, wisps, and a castle. *The Forgotten City* is The Forgotten
  (Pixolotl's home) in pixel art — a Teotihuacan city everyone takes for a ruin, lit by thin
  neon; swamp at the bottom, pyramid above; set `tf`, 18 tiles, map "Canals of the Sun".
  **Water** is a SoftVolume with three new numbers: `GravityScale` (the share of gravity
  left — buoyancy and gravity are simply added), `SinkSpeed` and `Drag`; a **current** is a
  SoftVolume that only carries (`Flow`, `IsMedium` off). Measured on the real character: in
  the sea a 10 m/s fighter swims 5.5 m/s, sinks 3 m/s, a jump is a 3.4 m stroke that can be
  repeated (an air jump is 8.3 m), a current carries 4 m/s, bubbles lift 4 m/s; swamp water
  is waded at 4 m/s. Holding **Down** in water swims down. Engine: `SoftVolumeSet` — a body
  can be in several volumes at once and they add up (it used to remember one, and leaving an
  inner volume forgot the outer); `MapCollision.CreateSoftVolume` shared by both map
  builders; **the arena now builds a Farview layer's SoftVolumes** (only ▶ Play did), which
  is how a sea is laid without using battlefield cells; `SoftVolumeTuning` + registry
  validation; realm chips for realms without a pool world. Tools: three painters,
  `audit_edges.py` (sprites cut by their own canvas), `mapkit` `collision=`. The content
  check gains soft-volume parity (arena vs Playtest) and a **physics probe** that runs the
  real character through every shipped water kind and through the shipped Loong's Nest map
  built as a run builds it. Not done, by decision or for lack of one: the Kingdom of Horror
  and The Forgotten are **not in the overworld pool** — their maps play from the map editor
  (adding a world changes what every seed generates); Cloud Court, v0.10.6's proposal for
  the Palace, is kept with no world (retagged `CC`); destroyable trees are not built; the
  water numbers are measured, not balanced; no real fight was played on the new maps.
  (Verification: `dotnet build`, 0 errors/warnings; headless content check, 482 checks,
  twice; ten mutation runs — each breaking one water mechanism: buoyancy, dive, carry,
  drag, sink cap, set membership, foe resistance, flip, and each builder's Farview volumes —
  each failing the check by name; all eight painters and all realm maps regenerated
  byte-identical; the four new or repainted maps and the map browser screenshotted through
  the real renderer and reviewed, which is where a dozen clipped sprites and a sea surface
  drawn a row above its water were found and fixed; headless boot of the main scene clean.)
- **0.10.8** — **Map editor: props are no longer stuck on the 2 m grid.** A placed tile can
  carry a sub-cell **nudge** — `SubX` / `SubY`, whole quarter cells (16 px = 0.5 m), −3..3.
  Select tiles and press **Alt + arrow** to slide them; a fourth step carries into the next
  cell, a step into an occupied cell or past the layer edge is refused (a nudge never
  overwrites), each press is one undo step, and the status bar reads the offset. The integer
  anchor still owns occupancy, erase and selection; the nudge moves art, effect area
  (collider / SoftVolume / hazard) and marker point together, so a nudged bench is stood on
  exactly where it is drawn — in the editor canvas, ▶ Play, a real run and the offline
  preview. Ground, autotiled fills and rule zones stay on the grid. Move, copy/paste and
  Flip H keep the nudge. A nudge of 0 is not written, so existing map files are unchanged and
  load as before. Engine: one placement function (`TilePlacement`) replaces the cell-to-pixel
  arithmetic that five builders and two Python tools each carried; `TileNudge` plans a step;
  the Python map kit and preview understand `nudge=`. Out of scope, by decision: moving map
  pieces, several tiles per cell, free pixel placement. (Verification: `dotnet build`, 0
  errors/warnings; headless content check, 315 checks, including a new arena-vs-Playtest
  nudge parity check; nine mutation runs, each breaking one nudge site and each failing the
  check by name; the editor driven end to end against a scratch save folder — select, nudge,
  carry, blocked, undo/redo, copy/paste, move, flip, save, reload, ▶ Play — 24 assertions;
  the nudged pieces located at the same world position in the editor canvas, the Playtest,
  the arena runtime and the offline preview. Regenerating the five realm maps with the
  updated kit leaves `Maps/` byte-identical.)
- **0.10.7** — **The realm maps actually reach the player, and the map browser is rebuilt.**
  Three separate reasons the v0.10.6 maps were not seen. (1) A run's map selection treated
  every file in `user://maps` as playable: an empty or half-built draft — which answers to
  every world and level until its author narrows it — was dealt to fights, usually ahead of
  the real map. Selection now only deals maps that pass `MapReadiness` (ground, one character
  spawn, an enemy spawn, a goal marker), and an unfinished copy of a built-in map falls back
  to the built-in. (2) The five realm maps were tagged `sea-level`, so two combat nodes in
  three in those worlds opened the legacy arena; they now serve every terrain band (`*`, the
  map kit's default), and the editor's Map info dialog can express `*` instead of silently
  narrowing it. (3) The browser listed only the user's own maps; the built-in maps, where the
  realm maps live, were never shown. **Map browser:** always four cards to a row and never
  wider than the window; each card is a live picture of the map with a bold name, small
  details and realm / level / status badges; a realm strip (the realm selector, one coloured
  chip per realm with counts), a search box, and filters for level, goal, terrain, source and
  sort; unfinished maps are hidden behind a toggle and can be archived (never deleted) with
  Clean up; built-in maps are listed and edited through a same-id copy; Create asks for a
  realm. Card pictures are framed on what is built, not on the whole grid, so a sparse beach
  map shows its floor and towers instead of sky. **Checks:** the headless content check now
  fails a shipped map that is not playable and a world with a kind of combat node no shipped
  map serves, and self-tests cover selection and picture framing. (Verification: `dotnet
  build`, 0 errors/warnings; headless content check, 293 checks, coverage 39/39 for all six
  worlds, plus two mutation runs proving the new checks fail on the old behaviour; the browser
  screenshotted in-engine at three window shapes; create / edit copy / clean up exercised end
  to end against a scratch save folder.)
- **0.10.6** — **Realm tile sets: every world gets its own art and its own kind of arena.**
  Five new combat-map tile sets, each in a different medium, with one built-in map apiece:
  **Starfield** (Starland — flat minimalist poster; vast and empty, colossal stone monuments;
  long range), **Wulin** (Banboo Maze — Chinese ink-wash; vertical, every bamboo a soft volume;
  assassins), **Dungeon** (HollowCastle — lit realism; crowded, lava, spikes, chains to climb),
  **Ghost Town** (TheDeserted — linocut print; two-storey duelling street) and **Cloud Court**
  (Palace of LOOING — cloisonné enamel; aerial, cloud soft volumes). 100 new tile kinds, painted
  by deterministic scripts (`Tools/realm_art/`); maps written as code (`Tools/realm_maps/`).
  Engine: realm tile sets with a palette **Realm** filter; one shared resolver for tile art and
  code-painted strip ground atlases that now draw in play; the Playtest and the arena build maps
  from shared parts, so real runs gain **parallax**, Closeview finally draws in front of the
  fighters, and prop sprites sit where the editor shows them; hazards are bound to scenes by
  data and touching lava tiles merge into one hazard; the arena backdrop covers large maps.
  New dev tools: a headless map content check and an in-engine map screenshot scene. Art
  direction: `Docs/Art/RealmStyleBible.md`. The beach keeps its look: its ground still draws
  as a seamless fill in play, and the three pieces on its parallax sky layer were re-placed
  (`Maps/seashore.json`) so the sun and clouds sit where they did now that real runs honour
  that layer's 0.55 parallax. (Verification:
  `dotnet build`, 0 errors/warnings; headless Godot content check, 224 checks over 127 tile
  kinds and 6 maps; all six maps rendered in-engine and reviewed.)
- **0.10.4** — **Pixolotl click boost and universal combat opening.** SOBRECARGA is now a
  click-activated 1.5× local-time burst lasting ten generated frames or three real seconds.
  Bubble collision and the fallback visual now match the authored 2 m diameter. The Arena owns
  a visible three-second opening countdown that freezes mission timers and gates ambient spawns,
  mission waves, and bosses alike. Debug character selection now closes its roster overlay so it
  cannot retain mouse focus over the newly selected body's BA. Old-project standalone Pixolotl
  bubble/ghost art is absent from this checkout; current fallback visuals remain in use pending
  those source assets.
- **0.10.3** — **Pixolotl motion and debug-swap fixes.** Shift now freezes all physical
  movement—including gravity, knockback, and carried momentum—between its authored rewind
  frame jumps and through recovery, while preserving the chosen frame velocity for release.
  E now uses robust held-key detection and adds a cyan active-time treatment. Debug body swaps
  retain only HP ratio and reset transient combat state, so a newly selected character can BA
  immediately rather than inheriting another body's reload or attack interval.
- **0.10.2** — **Pixolotl default-character integration.** New runs begin with Pixolotl
  leading the three-member active team (Pixolotl, Pomegraknight, PumpKing), while
  Cleopastar remains available on the bench. The direct Arena scene now also authors
  Pixolotl as its no-run body. Tab switching and held-item activation respect her skill
  commitment: E allows only movement and Branquias; Shift and its recovery allow neither.
- **0.10.1** — **Pixolotl temporal-control migration.** Pixolotl is playable through the
  debug protagonist roster with her 150 HP, 10 m/s route-building kit: pooled six-angle
  bubbles travel for 1.5 local-time seconds, rise, persist through foes once each, and
  live for 10 local-time seconds. Her E hold runs herself and all bubbles at 1.5× local
  time until release, ten generated frames, or 2.5 real seconds; her held Shift rewinds
  through the eight-frame path, restores historical velocity, reverses bubbles, and
  finishes with a 3×3 m Trapped control field plus vulnerable recovery. Added the generic
  local-time simulation contract (including debug self-tests) and canonical Trapped root
  support for players and foes, ready for future bullet-time content. (Verification:
  `dotnet build`, 0 errors/warnings; static scene/resource checks.)
- **0.10.0** — **Wonder-item prototype and Eidolon access.** Held items now persist unique
  instances and independent day/second cooldowns. FanChen's Heart, Yukai's Rope, and The
  Forgotten Kashaya, Pome's Bravery, and Pome's Seed have live combat passives and **F**-activated
  skills where applicable, delivered through Protect, Destroy, outer-BOSS, and Abandoned Cart
  rewards. Team Build now displays a stable-order 64 px icon backpack with hover labels. Pome's
  Bravery grants 60 OnFire stacks then converts in place to Seed; planting is deferred with the
  plantation system. TwistedReality is a possession: a BOSS death or
  fatal BOSS timer consumes it to restore the start of the current day. Its 4-day, no-stamina
  Bridge of Eidolon skill builds two violet legs and a midpoint Eidolon Shelter; Rest or Sharpen
  spends that Shelter's Blessing to cross. Generated LV4→LV5/`XX-S` passages are removed, so an
  LV4-origin Eidolon bridge is the only Zone-6 route. (Verification: `dotnet build`, 0 errors/
  warnings; static map/save/scene checks.)
- **0.9.0** — **Run slots, safe checkpoints, and pause.** Play now opens three persistent
  save slots: empty starts a run, occupied continues it. Versioned atomic snapshots retain the
  seed, map deltas (VOID/devour + reality bridges), node state, party/build/base stats, backpack,
  and counters while preserving unknown future fields. Esc in Map or Arena opens Continue,
  Settings, and Save & Quit. Battle checkpoints preserve the party and restart the same
  deterministic unfinished node rather than serializing live combat. Non-terminal goal/time
  resolution and Finish the Day auto-save; death/victory erase the slot. (Verification: `dotnet
  build`, 0 errors/warnings; static scene/input checks.)
- **0.8.1** — **Realm fields, one-way threshold, and city-based VOID pressure.** Every outer
  realm now rolls 3–5 Transportation Hubs and 4–6 degree-two Event nodes, with every new
  road/spoke rejected if it would cross or cover an existing path. Capitals sit beyond a central
  buffer, leaving an `XX-S` **Shelter** between each LV4 and LV5; this special Shelter crosses
  the singularity one-way and, like all current Hubs, only provides Rest, both Sharpen actions,
  and Team Build. Each outer city owns a deterministic clipped control field visible through the
  new Fields overlay. VOID devour now consumes the field: farthest half/all LV1 on days 10/20,
  farthest half/all LV2 on 30/40, all LV3 on 43, and all remaining outer cities on 45. Function
  nodes require a strict majority of their connected cities to have fallen. Reality bridges break
  if either endpoint is devoured and release their surviving endpoint for later reuse. (Verified:
  `dotnet build` and 120 deterministic seed maps for topology, field, devour, Shelter, and bridge
  invariants.)
- **0.8.0** — **Outer-world map reconstruction.** The five selected worlds receive seeded angular
  placement shares that sum to exactly 360°, but form five independent soft-edged flower petals:
  narrow beside the VOID and broad at asymmetric outer tips, with real sea gaps instead of
  adjoining wedges. Fixed-count combat nodes scatter first, then rank by
  VOID distance as LV4, LV3, `2-B`, `2-A`, `1-B`, `1-A`; every outer-world node reaches its inner
  `4-1` landmark through a short Euclidean spanning tree plus loops. The two final routes are
  always `LV3 → ? → LV4` and `LV3 → Shelter → LV4`, with their LV3 assignment seeded. Each world
  additionally rolls 1–3 Shelters and 1–3 Question Marks. A new global distance-sorted bridge
  pass selects 7–9 inter-world links (maximum two per realm pair), preserves a connected realm
  graph, and may insert a midpoint Shelter/Question function node. The former Voronoi territories
  and gameplay-looking barriers are removed: the atlas now draws triangulated coastlines, flat
  height tint/contours, and roads only, while the central VOID retains its existing generation.
  Map controls now use left-drag pan, right-drag player-pivot rotation, and the existing wheel
  zoom. Legacy combat-map terrain values `high`/`lowground` migrate to the canonical
  `high-ground`/`low-ground`. (Verification: `dotnet build`, 0 errors/warnings; 100 seeded maps
  checked for deterministic generation, placement-share totals, separated coasts, concave-coast
  triangulation, distance-ranked levels, local-road length, boss reachability, bridge rules,
  function routes/counts, and terrain labels.)
- **0.7.0** — **Authored combat maps are live.** Combat-node entry now deterministically selects
  a map by its authored world(s), hardship level(s), goal, and terrain instead of always using
  the fixed Arena. Map documents are v2 (v1's singular world field migrates safely): empty
  world/hardship filters mean all, goals default to claim/Collection, and terrain defaults to
  sea-level (high and lowground are ready for future overworld terrain generation). The new
  **Seashore** map is a real vertical slice for Pomegraknight's VanillaKindom (VK), levels 1–2,
  claim, sea-level: its character and respawn points, four Wonder Core goal points, map collision,
  and enemy nests load into the normal mission loop. Seashore mixes crabs/seagulls 50/50; crab
  nests are authored at rows ≤4, seagull nests at rows ≥5, and periodic spawning is now one foe
  every 4 seconds. Goal tiles are mission-relative: claim→Wonder Core points,
  protect→Condensed Core, destroy→enemy objectives, slaughter→unused. The map editor now exposes
  these attributes and spawn rules in **Map info**. (Verification: static checks + `dotnet build`.)
- **0.6.18** — **Map Creation playtest and environmental traversal.** The editor can now
  instantiate its current map with Pomegraknight, authored runtime collision, camera-anchored
  parallax, looping farview art, and deterministic opt-in Farview SoftVolumes. Effect-area
  painting now spans each complete multi-cell footprint and mirrors with Flip H. Platforms use a
  full-footprint fallback; authored narrow surfaces live solely in the global effect painter.
  SoftVolumes are enterable Area2D fields that preserve input, gravity, and jump launches while
  applying gradual resistance; clouds use a 0.3 stagnation index and palms use 0.1. The beach
  tsunami event darkens map visuals, adds visual wind/sway, and applies the wave's actor wind and
  hit payload. Scripts have been reorganized into the documented Foundation, Gameplay,
  Protagonists, Hazard, Orchestration, and UI modules. (Verification: `dotnet build`, 0 errors
  and 0 warnings.)
- **0.6.7** — **Map-creation rework (combat-map builder), per the new `Docs/MapCreation.gdd`.**
  Complete demolition + rebuild of `Scripts/MapCreation/` + `Scenes/MapCreation/` (built per
  `IMPLEMENTATION_REPORT.md` §11; main build landed in commit 98f4787, this version adds the
  review fixes + ship checklist). **Data layer** (`Scripts/MapCreation/Data/`, zero Godot,
  headless-testable): MapDocument/layers/sparse anchor-only tiles as STJ **properties** (fixes
  the "every save was `{}`" fields bug, with a `RoundTripSelfTest` boot guard), GUID file
  identity at `user://maps/<guid>.json` (fixes the duplicate-name overwrite bug; no
  `_index.json`), versioned+atomic `MapJson`, code-defined `TileRegistry` (18 starter defs
  incl. a 2×1 cloud, bonfire/freeze-pit hazards, spawns/goal/character, decorations), and a
  pure deterministic `RuleResolver` (rule tiles → flood-filled zones → per-zone
  `DetRandom.Sub` child streams, GDD §6). **Browser**: card grid (name/world/WxH/date),
  Create/Open/Rename/Duplicate/Delete. **Editor**: dedicated `GridView` child does ALL world
  drawing (fixes the draw-behind-children occlusion bug), manual pan/zoom (no Camera2D,
  wheel-to-cursor 0.25–4×), grid with 8-cell majors + LOD fade, layer-focus rendering (current
  layer 100% + sketchline, others 35% never 0), 8 tools (Paint/Erase/Rect/Marquee/Lasso/Move/
  Eyedropper/Bucket) with red-ghost rejection + whole-tile erase, 200-deep command stack (one
  stroke = one undo), full §7.3 shortcut set via InputMap (Cmd/Ctrl per-platform), layer panel
  enforcing the farview collision-only-at-parallax-(1,1)/loop-never policy (GDD §3), palette
  by category, canvas color + battlefield-bounds properties, and an in-editor "Preview
  generation" button (scratch-seed rule resolution, Esc clears). Runtime arena instantiation
  is deliberately NOT included (GDD §9 is contract-only, next milestone). Review fixes:
  Ctrl+V paste unreachable behind the bare-V tool shortcut (action-dispatch ordering), numpad
  zoom-out keycode, save-path IO guarding, id-less JSON rejected as not-a-map, stale selection
  refs on overwrite. *(0.6.1–0.6.6 shipped without changelog lines — see
  `IMPLEMENTATION_REPORT.md` §10 for that span. Static checks only — no toolchain this
  session.)*
- **0.6.0** — **First Team Build menu + wonder-item stub; PumpKing now testable; debug mode
  upgraded.** Three landings, all deliberately scoped:
  - **(a) PumpKing is playable/testable.** The character migrated in 0.5.3 is now actually
    reachable in the Arena via the 0.5.4 debug protagonist swap (key **4**) — no change to real
    progression (still Pomegraknight-only).
  - **(b) Debug mode upgraded.** On top of 0.5.4's key-4 protagonist page + `Docs/DEBUG_MODE.md`
    manual, the new shelter Team Build menu gains a **debug-mode visibility bypass**: with debug
    ON it also lists PumpKing and all 13 wonder items (tagged `[DBG]`) for assignment, without
    touching `RunState.Owned`/`ActiveBuild` or writing the catalog into the real backpack.
  - **(c) Minimal Team Build + item catalog stub.** New `Scripts/Items/ItemCatalog.cs` (id +
    display name for 13 items), one `ProtagonistState.HeldItemDefId` held slot, `RunState.
    HoldItem/UnholdItem` bookkeeping, and a **Team Build** menu at the shelter
    (`Scripts/Nodes/ShelterController.cs`) to assign a held item to a protagonist (a free
    management action, works with debug OFF too). Held-item provenance (`HeldItemFromBackpack`)
    keeps the debug bypass from ever materializing an item into the real economy.
  - **NOT in this release (still future work — `Docs/ITEMS.gdd` / T30 §4):** the full wonder-items
    economy — passives, item skills, day- and second-based cooldowns, perish/convert/plant
    lifecycle, Possession/Eternal tags, RolledStats, day-end item hooks, benching auto-return.
    Wonder items are inert id+name tokens for now. (Static checks only — no toolchain this
    session.)
- **0.5.4** — **Debug protagonist selector + debug manual.** With debug mode ON, key **4**
  opens a protagonist page on the `DebugManager` autoload (reachable from any scene, like the
  key-5 log viewer) listing every implemented protagonist from the new debug-layer
  `Scripts/Debug/ProtagonistRoster.cs` (Pomegraknight, PumpKing). Selecting one swaps the
  controlled body in-place in the Arena (position/signals/HUD/camera/HP-hydration re-wired via
  the normal `SetupPlayer` path) or queues the choice for the next Arena entry elsewhere —
  never touching `RunState.Owned`/`ActiveBuild` (real-run progression unaffected; gate is
  `DebugManager.Enabled`). New input action `debug_protagonist_page` (key 4). Fixes: the
  `SkipRequested` autoload-event subscriber leak (`GameManager._ExitTree` now unsubscribes) and
  a review-caught `_spawnPoint` mis-anchor on runtime-instanced bodies (new
  `CharacterController.SetSpawnPoint`). New **`Docs/DEBUG_MODE.md`** documents all debug
  tooling (DBG/SKIP/keys 4+5/F9/R/`DebugFoeLevel`/`DebugDay`), linked from 40-QA §1. (Static
  checks only — no toolchain this session.)
- **0.5.3** — PumpKing character migration: body + detachable-head sub-scene
  (`PumpKingHead.tscn`), full animation set, Soul free-flight kit (commit 8a3b73f).
- **0.5.2** — Pomegraknight sprite migration + animation automata (Unity sheets →
  AtlasTexture clips; commit 15e141e).
- **0.5.1** — Debug mode: DBG toggle, SKIP, live damage log + key-5 viewer, node jumping
  (`Scripts/Debug/`; commit b065886). *(0.5.1–0.5.3 lines back-filled at 0.5.4 — they
  originally shipped without changelog entries.)*
- **0.5.0** — **The run loop is playable end-to-end** (lands both roadmap milestones:
  v0.4.0 foe system + v0.5.0 node content; built per `IMPLEMENTATION_REPORT.md`, phases
  reviewed individually). **Foes** (`Scripts/Foes/`): BaseFoe FSM (patrol/sight/aggro),
  CrabFoe (Soft Shell, jump, spawn-on-death), SeagullFoe (patrol height, dive, Poop
  projectile/hazard), 8-level day-based scaling + evolution (`FoeStats`); old
  `Enemy.cs/.tscn` deleted. **Run layer** (`Scripts/Run/`): `RunState` autoload owns all
  run truth (day/stamina/visited/devour/party/cores/items), `BeginAdventure → scene →
  ReportGoal → EndDay` handshake, ordered `DayEndPipeline` (T30 §5), run-over/victory
  screen; `MapController` reduced to a view. **Missions** (`Scripts/Missions/`):
  Collection/Protect/Destroy/Slaughter rolled at mapgen (60:15:10:10) + structural Boss
  (LV4/LV6, placeholder scaled crab, 240/360 s permadeath timer), `GameManager` rebuilt
  as the arena integrator (procedural `ArenaBuilder` platforms/hazards, deterministic
  `FoeSpawner`, mission HUD with timer/progress/secondary bar/reward choice/Finish-the-
  Day, player HP carried through `ProtagonistState`). **Nodes**: Shelter Blessing
  actions (Rest / Sharpen ±10 ATK/DEF), generic `?`-EventRunner over authored
  `EventDef` verb data (`Scripts/Data/`), day-end summary toast on the map. WonderPage →
  wonder-core pickup. F9 = QA force-complete cheat (debug builds). All randomness
  through per-subsystem `DetRandom` sub-streams. (Verification: static only — no
  toolchain this session; run `dotnet build` at the next opportunity.)
- **0.3.7** — *Docs-only design-sync commit* (no runtime code changed). Resolved the last
  batch of pre-implementation design questions (Q22–32) and swept the docs to match:
  **in-run character leveling removed** across all 5 character GDDs — HP is now a flat base,
  permanent growth is the additive HP/ATK/DEF pools (Rest excess → max-HP pp, Sharpen → +10
  ATK/DEF), and **WonderPages renamed *wonder cores***; **Pomegraknight's Burning speed buff
  corrected +30% → +20%** to match the base OnFire status (code was already +20%); canonized
  the **Trapped** status (root: no input move/jump/dash, knockback-immune, gravity still
  applies, skills castable) in Sifu Pangda's GDD; added a Unity-port/Units provenance header
  to each character GDD. Instructions: added a `Gameplay.gdd` row to the 10-DESIGN ownership
  map, extended the TBD registry (#21 Ult model, #22 landing effects, #23 per-type victory
  loot, #24 Pixolotl realm), and fixed stale `Train`/`Conquer` terms in T30 and IDEAS. The
  GDD suite + `Instructions/` + `Tech/` are now cross-referenced and decision-logged, ready
  to drive the v0.4.0 foe build. (Verification: static/prose review only — no toolchain.)
- **0.2.1** — Damage mitigation now flows through **defense only**: removed the flat
  `DamageTakenMult` "damage reduction" multiplier (was only used by Fire Tornado's 0.6x); Fire
  Tornado now grants +66.7 defense via the same aggregatable `SetDefenseSource`/
  `ClearDefenseSource` mechanism Frozen uses, so there's a single damage-taken lever
  (`100/(100+defense)`) everywhere. Fixed the player rendering as a square: the placeholder
  sprite (`player_placeholder.svg`) was a 64×64 square regardless of the 44-wide collision
  box; both are now 48×64 (3:4 w:h). Bonfire/frozen-pit test hazards resized to match.
- **0.2.0** — Jump coyote time (0.2s grace after leaving a surface before a jump is forfeited,
  so 1-jump characters can edge-jump but not air-jump). Bumped `GroundAccel`/`AirAccel` ~20% for
  snappier control. Fire Tornado reshaped into a wide-and-short rectangle with a slight knockback
  instead of a launch. Screen shake now fires on every hit taken (player) or dealt (foe), via a
  static `ShakeCamera2D.Instance` so non-owning scripts (Enemy) can trigger it. **Hazard system:**
  `Hazard` base (Area2D, box collision built from `BoxSize` so it always matches the telegraph) +
  **FireHazard** (bonfire — 20pt OnFire stack + slight knockback every 0.25s), **FreezeHazard**
  (frozen pit — 20pt Frozen stack every 0.25s), **DamageHazard** (flat 20 dmg every 0.25s, no
  debuff). **TsunamiHazard** — one-shot pyramid sweep, 35% max-HP damage, a big leftward shove
  (delta-v solved from a 15 m target displacement), and a fixed 1s no-control window; spawned by
  **TsunamiTrigger** (a walk-into button). New stackable, self-decaying `DecayingDebuff`
  (10%/0.2s, integer, rounds up) backs **OnFire** (+20% move accel/speed, +0.2 aggregatable
  damage-dealt bonus) and **Frozen** (−20% move, +20% damage resistance) on both
  `CharacterController` and `Enemy`. 3 hazards placed on the arena's left edge for testing.
- **0.1.6** — Movement/combat core reconstruction. Velocity split into `intentVel` (input/gravity/
  jump/field) + `externalVel` (decaying impulses) so knockback finally works on players too;
  horizontal now has momentum (accel/friction). Per-skill `HitInfo` = damage + delta-v knockback +
  gain-no window (default 0.005·dmg; frozen control + animation). SoftVolume damps external impulses
  (viscous). Enemy rebuilt on the same model.
- **0.1.5** — Melee now hits when the cone overlaps a foe's body (radius-aware), not only its
  center. Per-character jump count (`MaxJumps`; Pomegraknight = 1) refreshed on ground/platform/
  SoftVolume, with a universal 0.3 s jump cooldown. Test tree made bigger and moved far right.
- **0.1.4** — Docs: added `KNOWLEDGE.md` (conventions + running Godot/C# caveats) and
  `CLAUDE.md` (read-first pointers + mandatory workflow: log every bug fix as a caveat,
  bump version per commit).
- **0.1.3** — Build fixes: Godot 4 has no `Label2D` (damage numbers rebuilt as Node2D+Label);
  `PomeSeed.Gravity` → `FallGravity` (was hiding `Area2D.Gravity`).
- **0.1.2** — Two platform kinds. The thin one-way **platform** (land/cross/drop-through) now has
  a sibling **SoftVolume** (`SoftVolume.cs`) — the go-inside "tree" archetype: stand on its one-way
  top or press-down to sink in; inside, falling halts and up/down move like left/right, capped by a
  **stagnation index** (0.5·maxSpeed) with a constant **gravity index** drift (0.1·maxSpeed). Applies
  to players *and* foes. A placeholder tree is placed in the arena.
- **0.1.1** — Standard units model (`Units.cs`: 2 m player / 8 m jump / 1 s ground jump ⇒
  g = 2048 px/s², 32 px/m). Named collision layers (Player/Foes/Ground/Platform/Projectile/
  Hazard). One-way platforms with **press-down drop-through** (hold = fall further; ground stays
  solid). Pome seeds **linger** where they land. Attack feedback: **camera shake**, enemy
  **blink**, real **knockback bounce**. **Damage-number** popups (red damage / green heal, size
  scales 20→100). **Version stamp** top-left; patch auto-bumps +0.0.1 per commit.
- **0.1.0** — Initial playable slice + Pomegraknight on a `CharacterController` base.


A **self-contained, playable vertical slice** now ships in this repo. The goal here was
*playability*, not feature parity — it proves out the core loop (arena + character +
skills + enemies + collectibles + win/lose) end-to-end so the fuller port below has a
skeleton to grow into. It is intentionally simpler than the full architecture in §1+.

### How to run it
1. Install Godot **4.7 (.NET/Mono build)** and .NET 8+ SDK.
2. Open this folder as a Godot project (the editor imports the SVG placeholders on first open).
3. Press **F5** (main scene is `res://Scenes/Arena.tscn`).

### Controls
| Action | Key / Mouse |
|---|---|
| Move | `A` / `D` (or `←` / `→`) |
| Jump / double-jump | `Space` |
| Melee combo (3-stage 15/15/30, mag 3, reload) | `J` or **Left Mouse** |
| Blush → self-ignite + Fire Tornado charge | `Left Shift` |
| Pome Seed Eruption (3 waves of gravity seeds) | `E` |
| Drop through platform (hold = fall further) | `S` / `Down` |
| Swim inside a soft volume (bamboo, cloud, water…) | `W` / `S` (or `↑` / `↓`) with `A` / `D`; `Space` is a jump stroke there, on the jump cooldown |
| Restart after win/lose | `R` |

Affected-range lines are drawn on-screen: the yellow **BA cone** (brightens on each
swing), the green **seed-launch cone** during E, and the orange **Fire Tornado box**
while it spins. Toggle via `ShowDebugRanges` on the character.

### The loop
Move around the arena, **collect 5 WonderPages** (gold, bobbing) to win while **crab foes**
spawn and chase you. Melee them in front of you; use Blush for a burst. Contact with a foe
costs HP with brief i-frames + knockback. Dying spends a life (3 total) and respawns you;
0 lives = Game Over. Win or lose, press `R` to replay.

### What was built (files)
```
Scripts/Gameplay/Characters/CharacterController.cs  Base playable char: movement/double-jump, HP/lives, i-frames,
                                knockback, death+respawn, Burning status, move penalty,
                                MeleeCone helper, debug-range draw hook, animation hook
Scripts/Protagonists/Pomegraknight/Pomegraknight.cs  First character: 3-stage combo w/ magazine+reload,
                                Blush + Fire Tornado, Pome Seed Eruption, burn passive, range lines
Scripts/Protagonists/Pomegraknight/PomeSeed.cs  Gravity seed projectile; per-wave shared hit registry
Scripts/Foes/                  BaseFoe hierarchy, crab/seagull foes and their projectiles
Scripts/Orchestration/Arena/GameManager.cs  Match/mission orchestration and run handshake
Scripts/UI/Hud.cs              HP, mission, party-switch and reward UI
Scripts/Gameplay/Combat/DecayingDebuff.cs  Stackable self-decaying status points;
                                backs the OnFire/Frozen hazard statuses
Scripts/Hazard/Hazard.cs        Base for a stationary periodic hazard box (collision built from
                                BoxSize; per-body tick timer; dispatches to Character/Enemy)
Scripts/Hazard/{Fire,Freeze,Damage}Hazard.cs  Bonfire / frozen pit / plain damage hazard
Scripts/Hazard/TsunamiHazard.cs  Animated 16x8-cell moving sweep (35% max HP, shove, stun)
Scripts/Hazard/TsunamiTrigger.cs  1x1 trigger: storm fade + shake + wave + restore
Scenes/Arena.tscn               Ground + 3 platforms + walls, spawn markers, HUD, player,
                                3 test hazards (bonfire/frozen pit/tsunami button) on the left
Scenes/Pomegraknight.tscn       Player (CharacterBody2D + Camera2D + FirePoint + empty AnimationPlayer)
Scenes/{Enemy,WonderPage,PomeSeed,Hud}.tscn
Assets/Sprites/*                Placeholder and production art, grouped like Scripts/
```
**Animation is stubbed, not skipped:** `Pomegraknight.tscn` has an empty `AnimationPlayer`,
`CharacterController.UpdateAnimator()` is the drive point, and BA/seed damage is applied inline
with a `// NOTE(animation)` marker showing where to move it onto AnimationPlayer call-method tracks.

`Scenes/Demo.tscn` + `Scripts/Protagonists/Legacy/Player.cs` are the original throwaway skeleton — kept for now,
safe to delete once the prototype is confirmed.

### How this maps to the full plan below
| Prototype (current) | Full port target (§1+) |
|---|---|
| `CharacterController` base + `Pomegraknight` subclass ✅ | same shape; add Pixolotl/PumpKing/Cleopastar |
| Direct `Input.IsActionJustPressed` in base `HandleAbilities` | `InputRouter` → `InputState` struct → `ChannelSystem` dispatch |
| Combo damage applied inline (anim hook noted) | Animation-event-driven damage on AnimationPlayer tracks |
| `PomeSeed` instantiated per shot | object-pooled projectiles |
| `GameManager.cs` (spawn+score+lives) | `GameManager` + `FoeManager` + `DifficultyManager` split |
| `Enemy.cs` (one crab, + burn DoT) | `BaseFoe` hierarchy (Crab/Drift/Seagull/Bee/Snake/Tsunami) |
| Single camera | Split-screen via two `SubViewport`s |
| Collision layers: 1=world, 2=player, 4=enemy, 8=pickup, seeds mask 4 | (adopt same convention) |

### Deliberate cuts (deferred to the phases below)
Two-player/split-screen, the ChannelSystem aim/trajectory/area skill types, object pooling,
real animation (AnimationPlayer is stubbed; sprites are static), audio, difficulty scaling,
Tsunami/hazards, other characters (Pixolotl/PumpKing/Cleopastar), leveling/status-VFX,
damage numbers, and gamepad polish. The §9 API cheat-sheet and per-file porting steps below
remain the roadmap for adding these.

Pomegraknight uses pixel units (~32 px/m); its exported stats are tuned for feel, not
1:1 with the Unity metric values in `CLAUDE.md` — reconcile these during full tuning.

### Not yet verified at runtime
This machine has **no Godot/.NET toolchain installed**, so the prototype was verified
*statically* (brace/paren balance, every `.tscn` resource path resolves, every `GetNode`
path matches its scene). First editor open is the real smoke test — see §10 Phase 1 checklist.

---

## 1. High-Level Architecture (Godot Edition)

### 1.1 Language Choice: **C# (.NET)**

Use Godot with .NET/C# — the existing codebase is ~12,000 lines of clean C# with zero LINQ, zero async/await, and no exotic Unity-only APIs. Most game logic (math, state machines, data structures) ports directly with only API surface changes. GDScript would require a full rewrite; C# in Godot 4 uses the same .NET 8 runtime and is production-ready.

### 1.2 Unity → Godot Concept Map

| Unity | Godot |
|---|---|
| `GameObject` | `Node` (any type) |
| `MonoBehaviour` | `Node` script (C# class extending a node type) |
| `Prefab` | `PackedScene` (`.tscn` file) |
| `Scene` (`.unity`) | `PackedScene` (`.tscn`) |
| `[SerializeField] private` | `[Export] private` |
| `Start()` | `_Ready()` |
| `Update()` | `_Process(double delta)` |
| `FixedUpdate()` | `_PhysicsProcess(double delta)` |
| `Time.deltaTime` | `(float)delta` (parameter) |
| `Time.time` | `Time.GetTicksMsec() / 1000.0f` |
| `GetComponent<T>()` | `GetNode<T>("path")` or `@onready` |
| `Instantiate(prefab)` | `PackedScene.Instantiate()` or `ResourceLoader.Load<PackedScene>().Instantiate()` |
| `Destroy(gameObject)` | `QueueFree()` |
| `StartCoroutine(IEnumerator)` | `async Task` / `await ToSignal(...)` |
| `WaitForSeconds(n)` | `await ToSignal(GetTree().CreateTimer(n), "timeout")` |
| `Debug.Log()` | `GD.Print()` |
| `Rigidbody2D` | `RigidBody2D` or `CharacterBody2D` |
| `Physics2D.OverlapCircle` | `PhysicsShapeQueryParameters2D` + direct space queries |
| `Animator` + Animation Events | `AnimationPlayer` + `call_method` tracks |
| `InputActionAsset` / Input System | `Input` singleton + Input Map |
| `LayerMask` | Collision layers (bitwise) |
| `Camera.main` | `GetViewport().GetCamera2D()` |
| `ScriptableObject` | `Resource` |
| `TMP_Text` | `Label` / `RichTextLabel` |
| `SceneManager.LoadScene()` | `GetTree().ChangeSceneToFile()` |
| `InvokeRepeating()` | `Timer` node or `SceneTreeTimer` |
| `#if UNITY_EDITOR` / Gizmos | `#if TOOLS` / `_Draw()` |

### 1.3 Target Folder Structure (Godot Project)

For the `.cs` script from Unity, godot filetype or cs type are all accepted, based on the feasability.
Original project direction: `/Users/cyclops/GloryOfFableland`

```
res://
├── Characters/
│   ├── Base/
│   │   ├── CharacterController.cs
│   │   ├── PlayerAgent.cs
│   │   └── CharacterController.tscn   (base scene with shared nodes)
│   ├── Pomegraknight/
│   │   ├── Pomegraknight.cs
│   │   ├── Pomegraknight.tscn
│   │   ├── PomeSeed.cs
│   │   └── PomeSeed.tscn
│   ├── Cleopastar/
│   ├── Pixolotl/
│   └── PumpKing/
├── Foes/
│   ├── BaseFoe.cs
│   ├── FoeManager.cs
│   ├── CrabFoe/
│   ├── DriftFoe/
│   ├── SeagullFoe/
│   ├── BeeFoe/
│   ├── SnakeFoe/
│   └── Tsunami/
├── Projectiles/
│   ├── BaseProjectile.cs
│   ├── PixelBubble/
│   ├── PomoSeed/
│   ├── PoopProjectile/
│   ├── RollingBall/
│   └── CleopastarStar/
├── Gameplay/
│   ├── GameManager.cs
│   ├── DifficultyManager.cs
│   ├── CameraController.cs
│   ├── ChannelSystem.cs
│   ├── WonderPage.cs
│   └── WonderPageCollector.cs
├── Input/
│   ├── InputRouter.cs
│   └── InputState.cs
├── UI/
│   ├── PlayerHUDController.cs
│   ├── AnnouncementHUD.cs
│   ├── DamageNumberManager.cs
│   ├── EmotionTracker.cs
│   ├── CharacterBubble.cs
│   └── CharacterStatusVFX.cs
├── Collectable/
│   ├── HealthPickup.cs
│   ├── HeldItem.cs (Resource)
│   └── FastClawCollectible.cs
├── Maps/
│   └── MainArena.tscn
├── Assets/Sprites/   (copied from Unity Assets/Sprites/)
├── Audio/            (copied from Unity Assets/Audio/)
└── project.godot
```

### 1.4 Godot Node Hierarchy (MainArena.tscn)

```
MainArena (Node2D)
├── Camera2D (for fullscreen or one camera for split-screen)
├── TileMapLayer (ground / platforms)
├── HazardAreas (Node2D)
│   ├── FireHazard (Area2D)
│   └── FatalHazard (Area2D)
├── P1_Agent (Node2D)
│   ├── InputRouter.cs
│   ├── ChannelSystem.cs
│   ├── PlayerHUDController.cs
│   ├── EmotionTracker.cs
│   ├── CharacterStatusVFX.cs
│   ├── WonderPageCollector.cs
│   └── CharacterContainer (Node2D)  ← characters parented here
├── P2_Agent (Node2D)  (same structure)
├── GameManager (Node)
├── DifficultyManager (Node)
├── FoeManagers (Node2D)
│   ├── FoeManager_Crab (Node)
│   ├── FoeManager_Drift (Node)
│   └── ...
├── AnnouncementHUD (CanvasLayer)
├── DamageNumberManager (Node2D)
├── WonderPages (Node2D)
└── SpawnPoints (Node2D)
    ├── PlayerSpawns/
    └── PageSpawns/
```

### 1.5 Data Flow (unchanged from Unity)

```
Input (keyboard/mouse/gamepad)
  → InputRouter (one per player, outputs InputState struct)
    → CharacterController._Process() → HandleAbilities()
      → ChannelSystem.Activate(skillName, direction, magnitude)
        → Character subclass HandleBA/HandleSkill1/HandleSkill2/HandleSkillUlt()
          → spawns projectiles, applies damage, triggers effects
```

---

## 2. Setup — Godot Project Creation

### Step 2.1: Install Prerequisites
- Install Godot 4.4+ (with .NET support): `brew install godot-mono` (macOS) or download from godotengine.org
- Verify: `godot --version` and `dotnet --version` (needs .NET 8+)

### Step 2.2: Create Project
```bash
mkdir -p ~/GloryOfFableland-Godot
cd ~/GloryOfFableland-Godot
godot --editor &  # Creates new project via launcher, select .NET
```
- Project name: `Glory of Fableland`
- Renderer: **Compatibility** (2D game, no 3D needed)
- Version control: Git init immediately

### Step 2.3: Input Map Setup
Open `Project → Project Settings → Input Map` and add these actions:

```
move_left    → A key, Left arrow, Gamepad Left Stick Left
move_right   → D key, Right arrow, Gamepad Left Stick Right
move_up      → W key, Up arrow, Gamepad Left Stick Up
move_down    → S key, Down arrow, Gamepad Left Stick Down
jump         → Space, Gamepad Button South (A/Cross)

basic_attack → Left Mouse Button, Gamepad Right Trigger
skill1       → Left Shift, Gamepad Left Shoulder (L1)
skill2       → E key, Gamepad Right Shoulder (R1)
ult          → Q key, Gamepad Left Trigger (L2)
use_item     → F key, Gamepad Button East (B/Circle)
drop_item    → Right Mouse Button, Gamepad Button North (Y/Triangle)

aim_horizontal → Mouse motion X, Gamepad Right Stick X
aim_vertical   → Mouse motion Y, Gamepad Right Stick Y
```

### Step 2.4: Copy Assets
```bash
# From Unity project to Godot project
cp -r ~/GloryOfFableland/Assets/Sprites ~/GloryOfFableland-Godot/Assets/Sprites
cp -r ~/GloryOfFableland/Assets/Audio ~/GloryOfFableland-Godot/Audio
```

### Step 2.5: Create Folder Structure
Create all folders listed in §1.3. Commit.

---

## 3. Phase 1 — Prototype: Map + Camera + Input (Week 1, Days 1-3)

> **Goal:** A navigation-ready arena with a working camera and input system. No characters yet.

### Day 1: MainArena Map

#### Task 1.1: Create MainArena.tscn
- Root node: `Node2D` named "MainArena"
- Add `Camera2D` as child, enable `Current`, set zoom `(1, 1)`, limit to map bounds
- Add `TileMapLayer` node for the ground

#### Task 1.2: Build Arena Layout
- The arena is 80×50 world units (from Unity `CameraController.mapWidth/mapHeight`)
- Ground level at y=0, spanning x: 0 to 80
- Platforms at various heights for vertical gameplay
- Reference the Unity scene visually: open `Assets/Scenes/MainArena.unity` in Unity Editor to see the layout
- Paint ground tiles using a simple colored rectangle sprite as placeholder
- Add invisible `StaticBody2D` walls at arena edges (x=0, x=80) with `CollisionShape2D`

#### Task 1.3: Create Spawn Point Markers
- Create `Marker2D` nodes grouped under `SpawnPoints/PlayerSpawns/` (10 markers)
- Create `Marker2D` nodes grouped under `SpawnPoints/PageSpawns/` (5 markers)

### Day 2: Camera System

#### Task 2.1: Port CameraController.cs
```
Source: Assets/Scripts/Gameplay/CameraController.cs
Target: res://Gameplay/CameraController.cs
```

Key changes:
- No `Camera` component reference → use `Camera2D` node reference
- `Screen.width/height` → `DisplayServer.WindowGetSize()`
- `Vector3.Lerp` → `Position.Lerp()`
- `Time.deltaTime` → `(float)delta` in `_Process`
- `Mathf.Clamp` → `Mathf.Clamp`
- `OnDrawGizmos()` → `_Draw()` (Godot's debug draw)
- Split-screen: Use two `SubViewport` nodes instead of `Camera.rect`
  - For the prototype, implement single-camera first; split-screen comes later

```csharp
// Godot CameraController skeleton
using Godot;

public partial class CameraController : Node2D
{
    [Export] public bool IsSplitScreen = false;
    [Export] public float CameraWidth = 25f;
    [Export] public float MapWidth = 80f;
    [Export] public float MapHeight = 50f;
    [Export] public float SmoothSpeed = 5f;

    public Node2D Target1;
    public Node2D Target2;
    public Vector2 ShakeOffset;

    private Camera2D _camera1;
    private Camera2D _camera2;
    private float _cameraHeight;

    public override void _Ready()
    {
        _camera1 = GetNode<Camera2D>("Camera2D"); // or find
        _cameraHeight = CameraWidth / GetViewport().GetVisibleRect().Size.Aspect();
        // SetupCameras() equivalent
    }

    public override void _Process(double delta)
    {
        if (Target1 != null) UpdateCamera(_camera1, Target1, (float)delta);
        // Remove shake offset each frame (or decay it)
    }

    private void UpdateCamera(Camera2D cam, Node2D target, float delta)
    {
        Vector2 targetPos = target.GlobalPosition;
        Vector2 smoothed = cam.GlobalPosition.Lerp(targetPos, SmoothSpeed * delta);
        smoothed.X = Mathf.Clamp(smoothed.X, CameraWidth / 2f, MapWidth - CameraWidth / 2f);
        smoothed.Y = Mathf.Clamp(smoothed.Y, _cameraHeight / 2f, MapHeight - _cameraHeight / 2f);
        cam.GlobalPosition = smoothed + ShakeOffset;
    }

    public void SetTarget1(Node2D t) => Target1 = t;
    public void SetTarget2(Node2D t) => Target2 = t;
}
```

### Day 3: Input System

#### Task 3.1: Port InputState struct
```
Source: Assets/Input/InputRouter.cs (InputState struct)
Target: res://Input/InputState.cs
```
Direct port — the struct is pure data with no Unity dependencies:

```csharp
// res://Input/InputState.cs
using Godot;

public struct InputState
{
    // Movement
    public float MoveX;

    // Aiming
    public Vector2 AimDirection;
    public float AimMagnitude;

    // Jump
    public bool JumpDown;

    // Skills
    public bool BasicAttackHeld;
    public bool BasicAttackDown;
    public bool BasicAttackUp;
    public bool Skill1Down;
    public bool Skill2Down;
    public bool UltDown;
    public bool UseHeldItemDown;
    public bool DropWonderItemDown;
}
```

#### Task 3.2: Port InputRouter.cs

Key mapping (Unity → Godot Input):
- `Keyboard.current.aKey.isPressed` → `Input.IsKeyPressed(Key.A)`
- `Keyboard.current.spaceKey.wasPressedThisFrame` → `Input.IsActionJustPressed("jump")`
- `Mouse.current` position → `GetViewport().GetMousePosition()`
- `Camera.main.ScreenToWorldPoint()` → `GetViewport().GetCamera2D().GetScreenTransform().AffineInverse() * screenPos`
  - Or use `GetGlobalMousePosition()` directly
- `Gamepad.all` → `Input.GetConnectedJoypads()`
- `gp.leftStick.ReadValue()` → `Input.GetJoyAxis(deviceId, JoyAxis.LeftX)` / `JoyAxis.LeftY`
- `gp.rightStick.ReadValue()` → `Input.GetJoyAxis(deviceId, JoyAxis.RightX)` / `JoyAxis.RightY`
- `gp.rightTrigger.ReadValue()` → `Input.GetJoyAxis(deviceId, JoyAxis.RightTrigger)`
- `wasPressedThisFrame` → `Input.IsActionJustPressed()`
- `wasReleasedThisFrame` → `Input.IsActionJustReleased()`

```csharp
// res://Input/InputRouter.cs — skeleton
using Godot;

public partial class InputRouter : Node
{
    [Export] public int PlayerID = 1;
    [Export] public float MouseDeadZonePx = 10f;

    public Node2D CharacterTransform { get; set; }
    public InputState State { get; private set; }

    private bool _usingGamepad;
    private Camera2D _cam;

    public override void _Ready()
    {
        _cam = GetViewport().GetCamera2D();
    }

    public override void _Process(double delta)
    {
        DetectInputDevice();
        State = BuildState();
    }

    private void DetectInputDevice()
    {
        var joypads = Input.GetConnectedJoypads();
        int gpIndex = PlayerID - 1;
        _usingGamepad = gpIndex < joypads.Count;
    }

    private InputState BuildState()
    {
        var s = new InputState();
        if (_usingGamepad)
            FillFromGamepad(ref s);
        else
            FillFromKeyboardMouse(ref s);
        return s;
    }

    private void FillFromKeyboardMouse(ref InputState s)
    {
        s.MoveX = 0f;
        if (Input.IsActionPressed("move_left"))  s.MoveX -= 1f;
        if (Input.IsActionPressed("move_right")) s.MoveX += 1f;
        s.JumpDown = Input.IsActionJustPressed("jump");
        s.Skill1Down = Input.IsActionJustPressed("skill1");
        s.Skill2Down = Input.IsActionJustPressed("skill2");
        s.UltDown = Input.IsActionJustPressed("ult");
        s.UseHeldItemDown = Input.IsActionJustPressed("use_item");
        s.DropWonderItemDown = Input.IsActionJustPressed("drop_item");

        // Mouse aim
        s.BasicAttackHeld = Input.IsActionPressed("basic_attack");
        s.BasicAttackDown = Input.IsActionJustPressed("basic_attack");
        s.BasicAttackUp   = Input.IsActionJustReleased("basic_attack");

        Vector2 mouseWorld = GetGlobalMousePosition();
        Vector2 charWorld = CharacterTransform?.GlobalPosition ?? Vector2.Zero;
        Vector2 delta = mouseWorld - charWorld;
        if (delta.Length() > 0.05f)
        {
            s.AimDirection = delta.Normalized();
            s.AimMagnitude = 1f;
        }
        else
        {
            s.AimDirection = Vector2.Right;
            s.AimMagnitude = 0f;
        }
    }

    private void FillFromGamepad(ref InputState s)
    {
        int deviceId = PlayerID - 1;
        // Left stick movement
        float lsX = Input.GetJoyAxis(deviceId, JoyAxis.LeftX);
        s.MoveX = Mathf.Abs(lsX) > 0.15f ? lsX : 0f;

        s.JumpDown = Input.IsActionJustPressed("jump");

        // Right stick aim
        float rsX = Input.GetJoyAxis(deviceId, JoyAxis.RightX);
        float rsY = Input.GetJoyAxis(deviceId, JoyAxis.RightY);
        float rsMag = Mathf.Sqrt(rsX * rsX + rsY * rsY);
        if (rsMag > 0.15f)
        {
            s.AimDirection = new Vector2(rsX, rsY).Normalized();
            s.AimMagnitude = Mathf.Clamp(rsMag, 0f, 1f);
        }
        else
        {
            s.AimDirection = Vector2.Right;
            s.AimMagnitude = 0f;
        }

        s.BasicAttackHeld = Input.GetJoyAxis(deviceId, JoyAxis.RightTrigger) > 0.5f;
        s.BasicAttackDown = Input.IsActionJustPressed("basic_attack");
        s.BasicAttackUp   = Input.IsActionJustReleased("basic_attack");
        s.Skill1Down = Input.IsActionJustPressed("skill1");
        s.Skill2Down = Input.IsActionJustPressed("skill2");
        s.UltDown = Input.IsActionJustPressed("ult");
        s.UseHeldItemDown = Input.IsActionJustPressed("use_item");
    }
}
```

#### Task 3.3: Verify Input Loop
- Attach `InputRouter` to a test node in the scene
- Add temporary `GD.Print()` to log input state each frame
- Run the scene, verify keyboard and gamepad input both produce correct values

---

## 4. Phase 2 — Pomegraknight: The First Character (Week 1 Days 4-5 + Week 2 Days 1-5)

> **Goal:** Pomegraknight fully playable — movement, BA 3-hit combo, Blush, Pome Seed Eruption, Fire Tornado, HP/damage, death/respawn, HUD.

### Step 4.0: Understand What You're Porting

Before writing any code, read these Unity source files:
1. `CharacterController.cs` (1159 lines) — the base class
2. `Pomegraknight.cs` (594 lines) — the character implementation
3. `ChannelSystem.cs` (290 lines) — skill dispatch
4. `PlayerAgent.cs` (320 lines) — player slot manager
5. `BaseFoe.cs` (467 lines) — enemy base (needed for hit detection targets)
6. `PomeSeed.cs` (212 lines) — the projectile spawned by E

### Week 2 Day 1: ChannelSystem

#### Task 4.1: Port ChannelSystem.cs
```
Source: Assets/Scripts/Gameplay/ChannelSystem.cs
Target: res://Gameplay/ChannelSystem.cs
```

Changes:
- `MonoBehaviour` → `Node`
- `FindObjectsByType<CharacterController>` → `GetTree().GetNodesInGroup("Character")`
- `FindObjectsByType<BaseFoe>` → `GetTree().GetNodesInGroup("Foe")`
- `Mouse.current` → `Input.GetLastMouseVelocity()` for mouse detection
- `Camera.main.ScreenToWorldPoint()` → use `GetViewport().GetCamera2D().GetScreenTransform()`
- `Debug.Log` → `GD.Print`
- `SkillRegistration` class: `Action` → `System.Action`, `[Serializable]` → keep (C# is fine)

Godot-specific: Characters and foes will need to add themselves to groups:
```csharp
// In CharacterController._Ready():
AddToGroup("Character");

// In BaseFoe._Ready():
AddToGroup("Foe");
```

The `ChannelType` enum and resolution logic ports directly — the math (`Mathf.Atan2`, `Mathf.DeltaAngle`, `Mathf.Deg2Rad`) exists identically in Godot's `Mathf` class.

### Week 2 Day 2: CharacterController Base

#### Task 4.2: Port CharacterController.cs

This is the largest single file. Use `CharacterBody2D` as the base node type (it provides built-in `Velocity`, `MoveAndSlide()`, and ground detection).

```
Source: Assets/Scripts/Characters/BaseCharacter/CharacterController.cs (1159 lines)
Target: res://Characters/Base/CharacterController.cs
```

**Step-by-step porting strategy:**

**4.2.1: Class declaration and node type**
```csharp
// Unity
public class CharacterController : MonoBehaviour

// Godot — extend CharacterBody2D for built-in physics
public partial class CharacterController : CharacterBody2D
```

**4.2.2: Inner types** — Buff, BuffType, FiringSegment: direct port, no changes.

**4.2.3: Fields**
- `[Header("...")]` → `[ExportGroup("...")]`
- `[Tooltip("...")]` → `[Export(PropertyHint.MultilineText, "...")]` or just comment above
- `[SerializeField] private` → `[Export] private`
- `[HideInInspector]` → `// private field, no export`
- `Rigidbody2D rb` → remove — `CharacterBody2D` has built-in `Velocity`
- `Collider2D col` → remove — `CharacterBody2D` manages its own collider
- `SpriteRenderer spriteRenderer` → `Sprite2D` node (get via `@onready`)
- `Animator animator` → `AnimationPlayer` node (get via `@onready`)

**4.2.4: `_Ready()` (was `Start()`)**
```csharp
public override void _Ready()
{
    // Get node references
    _sprite = GetNode<Sprite2D>("Sprite2D");
    _animPlayer = GetNode<AnimationPlayer>("AnimationPlayer");
    _inputRouter = GetParent().GetNode<InputRouter>("InputRouter"); // lives on PlayerAgent
    _channelSystem = GetParent().GetNode<ChannelSystem>("ChannelSystem");

    // Init character-specific stats
    InitCharacter();

    // Derive jump physics
    _gravity = -(2f * jumpHeight) / (timeToApex * timeToApex);
    _jumpVelocity = (2f * jumpHeight) / timeToApex;

    jumpsRemaining = maxJumps;
    currentAmmo = magazineSize;

    RegisterSkillsInternal();
    RegisterSkills();
}
```

**4.2.5: `_Process(double delta)` (was `Update()`)**
```csharp
public override void _Process(double delta)
{
    float dt = (float)delta;
    if (controlsLocked) return;

    GetInput();
    UpdateStatusEffects(dt);
    UpdateBuffs(dt);
    HandleAbilities();
    UpdateFirePoint(dt);
    UpdateAmmo(dt);
    UpdateAnimator(dt);
}
```

**4.2.6: `_PhysicsProcess(double delta)` (was `FixedUpdate()`)**
```csharp
public override void _PhysicsProcess(double delta)
{
    float dt = (float)delta;
    if (controlsLocked) return;

    if (isFreeFlying)
    {
        HandleMovement();
        HandleFreeFlying();
        Velocity += externalForce;
        externalForce = Vector2.Zero;
        MoveAndSlide();
        return;
    }

    CheckGrounded();

    if (isGravityExempt)
        Velocity = new Vector2(Velocity.X, 0f);
    else if (isFloating)
        ApplyFloatingGravity(dt);
    else
        ApplyGravity(dt);

    HandleMovement();
    HandleJump();

    Velocity += externalForce;
    externalForce = Vector2.Zero;
    MoveAndSlide();
}
```

**4.2.7: Ground detection**
Unity uses `Physics2D.OverlapCircle(groundCheckPoint.position, radius, layerMask)`.
Godot `CharacterBody2D` has built-in `IsOnFloor()` → use it.

```csharp
void CheckGrounded()
{
    isGrounded = IsOnFloor();
    if (isGrounded)
    {
        lastGroundedTime = Time.GetTicksMsec() / 1000.0f;
        jumpsRemaining = maxJumps;
    }
}
```

**4.2.8: Gravity and jump**
Godot `CharacterBody2D.Velocity` replaces manual `rb.linearVelocity` manipulation:
```csharp
void ApplyGravity(float dt)
{
    if (IsOnFloor() && Velocity.Y <= 0f)
    {
        Velocity = new Vector2(Velocity.X, 0f);
        return;
    }
    float vy = Velocity.Y + _gravity * gravityMultiplier * dt;
    Velocity = new Vector2(Velocity.X, Mathf.Max(vy, maxFallSpeed));
}

void HandleJump()
{
    if (isStunned) return;

    float now = Time.GetTicksMsec() / 1000.0f;
    bool coyote = now - lastGroundedTime <= coyoteTime;
    bool buffered = now - lastJumpPressedTime <= jumpBufferTime;
    bool canJump = IsOnFloor() || (coyote && jumpsRemaining == maxJumps) || jumpsRemaining > 0;

    if (buffered && canJump)
    {
        Velocity = new Vector2(Velocity.X, _jumpVelocity);
        jumpsRemaining--;
        lastJumpPressedTime = -999f;
    }
}
```

**4.2.9: Movement**
```csharp
void HandleMovement()
{
    float speed = moveSpeed;
    if (isBurning) speed *= 1.3f;
    if (isIcy)     speed *= 0.6f;
    if (isStunned) speed  = 0f;

    float control = IsOnFloor() ? 1f : airControl;
    float targetVX = horizontalInput * speed * control;

    Velocity = new Vector2(targetVX, Velocity.Y);

    // Flip sprite
    if (horizontalInput > 0.01f) { facingRight = true;  _sprite.FlipH = false; }
    else if (horizontalInput < -0.01f) { facingRight = false; _sprite.FlipH = true; }
}
```

**4.2.10: Coroutines → async/await**
This is the most significant API change. Map all `IEnumerator` coroutines to `async void` or `async Task`:

| Unity | Godot |
|---|---|
| `StartCoroutine(Routine())` | `_ = Routine();` (fire-and-forget async void) |
| `StopCoroutine(nameof(Routine))` | Use `CancellationTokenSource` and `Cancel()` |
| `yield return new WaitForSeconds(n)` | `await ToSignal(GetTree().CreateTimer(n), "timeout")` |
| `yield return null` | `await ToSignal(GetTree(), "process_frame")` |
| `yield break` | `return;` |

Example — `FlashOnHit`:
```csharp
// Unity
IEnumerator FlashOnHit()
{
    spriteRenderer.color = Color.red;
    yield return new WaitForSeconds(0.12f);
    if (!isDead) spriteRenderer.color = original;
}

// Godot
async void FlashOnHit()
{
    _sprite.Modulate = Colors.Red;
    await ToSignal(GetTree().CreateTimer(0.12f), "timeout");
    if (!isDead) _sprite.Modulate = _originalColor;
}
```

Example — `TransformationProtection`:
```csharp
// Unity
IEnumerator TransformationProtection(float duration)
{
    controlsLocked = true;
    yield return new WaitForSeconds(duration);
    controlsLocked = false;
}

// Godot
async void TransformationProtection(float duration)
{
    controlsLocked = true;
    await ToSignal(GetTree().CreateTimer(duration), "timeout");
    controlsLocked = false;
}
```

**4.2.11: Hit detection (Physics2D → Godot queries)**
```csharp
// Unity: Physics2D.OverlapCircleAll(transform.position, range)
// Godot:
var spaceState = GetWorld2D().DirectSpaceState;
var query = new PhysicsShapeQueryParameters2D();
var circleShape = new CircleShape2D();
circleShape.Radius = range;
query.Shape = circleShape;
query.Transform = new Transform2D(0, GlobalPosition);
query.CollisionMask = /* layer mask for characters + foes */;
var results = spaceState.IntersectShape(query);
foreach (var result in results)
{
    Node2D body = (Node2D)result["collider"];
    // ...
}
```

**4.2.12: Animator → AnimationPlayer**
```csharp
// Unity
animator.SetBool("IsGrounded", isGrounded);
animator.SetFloat("Speed", speed);
animator.SetTrigger("Jump");

// Godot — use string names or StringName constants
_animPlayer.Set("parameters/conditions/IsGrounded", isGrounded);

// For triggers: use a method-call track in AnimationPlayer,
// or use a parameter system with AnimationTree
// Simpler approach for the prototype: just call methods directly
// instead of going through animation parameters. The animation
// parameters in Unity were used because Unity forces it.
// In Godot, you can call methods on the script directly.
```

**For the prototype, bypass animation-driven combat timing:**
Instead of Unity Animation Events driving `OnComboHit()`, use timer-based callbacks:
```csharp
// Pomegraknight combo: fire the hit after a timed delay instead of
// waiting for an animation event
async void TriggerComboStage(int stage)
{
    float hitDelay = stage switch
    {
        0 => 0.25f, // Slash1: hit at frame 4 of 6 (0.25s into 0.5s clip)
        1 => 0.00f, // Slash2: hit at frame 1 of 4 (0s into 0.333s clip)
        2 => 0.25f, // Slash3: hit at frame 4 of 5 (0.25s into 0.417s clip)
        _ => 0.25f
    };

    // Play animation
    _animPlayer.Play(k_SlashAnimNames[stage]);

    // Wait for the hit frame
    await ToSignal(GetTree().CreateTimer(hitDelay), "timeout");

    // Perform hit detection
    OnComboHit(stage);
}
```

### Week 2 Day 3: Pomegraknight Implementation

#### Task 4.3: Port Pomegraknight.cs

```
Source: Assets/Scripts/Characters/Pomegraknight/Pomegraknight.cs (594 lines)
Target: res://Characters/Pomegraknight/Pomegraknight.cs
```

**Key ports:**

**4.3.1: InitCharacter()** — direct port, just change `Debug.LogError` → `GD.PrintErr`

**4.3.2: HandleBA (3-hit combo)**
- Same logic: ammo acts as combo counter
- Animation triggers become `_animPlayer.Play("slash_1")` etc.
- `StopCoroutine`/`StartCoroutine` → `SwingPenaltyRoutine()` becomes async

**4.3.3: HandleSkill1 (Blush)**
- `ApplyBurning(blushDuration)` — ported from base class
- `animator.SetTrigger(ANIM_BLUSH)` → `_animPlayer.Play("blush")`
- Fire tornado window: same timer logic (`Time.time` → `Time.GetTicksMsec()/1000f`)

**4.3.4: HandleSkill2 (Pome Seed Eruption)**
- `SeedEruptionRoutine` becomes async
- `FireSeedWave(count)` spawns seeds — requires PomeSeed.tscn

**4.3.5: FireTornadoRoutine**
- `controlsLocked` logic identical
- `yield return new WaitForSeconds(tornadoTickInterval)` → `await ToSignal(GetTree().CreateTimer(interval), "timeout")`
- Hit detection: `Physics2D.OverlapBoxAll` → Godot `IntersectShape` with `RectangleShape2D`

**4.3.6: PerformSlashHitDetection**
- `Physics2D.OverlapCircleAll` → Godot `IntersectShape` with `CircleShape2D`
- Facing angle logic identical
- Get character/foe components via `GetNode<>()` or groups

### Week 2 Day 4: Pomegraknight.tscn Scene + PomeSeed

#### Task 4.4: Create Pomegraknight.tscn

```
Pomegraknight (CharacterBody2D)
├── Sprite2D
├── CollisionShape2D (CapsuleShape2D or RectangleShape2D)
├── AnimationPlayer
├── PomeSeedSpawnPoint (Marker2D)
└── FireVFX (GpuParticles2D, optional for prototype)
```

- Attach `Pomegraknight.cs` script
- Set collision layer/mask: layer 2 for "Characters", mask to include "Ground", "Foes", "Characters"
- Configure `CharacterBody2D` motion mode: `Grounded`

#### Task 4.5: Port PomeSeed.cs + Create PomeSeed.tscn

```
Source: Assets/Scripts/Projectiles/PomoSeed.cs (212 lines)
Target: res://Characters/Pomegraknight/PomeSeed.cs + PomeSeed.tscn
```

PomeSeed uses gravity-affected `Rigidbody2D` — in Godot, use `RigidBody2D`:
- `rb.linearVelocity` → `LinearVelocity`
- Wave hit tracking (`HashSet<int>`) — identical logic
- `Destroy(gameObject, lifetime)` → set `Timer` node for lifetime, then `QueueFree()`
- Contact detection: connect `body_entered` signal or override `_OnBodyEntered()`

PomeSeed.tscn:
```
PomeSeed (RigidBody2D)
├── Sprite2D
├── CollisionShape2D (CircleShape2D)
└── LifetimeTimer (Timer, OneShot, autostart with lifetime duration)
```

PomeSeed.cs uses `Init(launchVel, waveHits, lifetime, isBurning, burnDebuffDur, ownerCol)` for per-wave shared hit sets. Port directly — the `Physics2D.IgnoreCollision` call becomes setting collision mask to exclude the owner's layer temporarily.

#### Task 4.6: PomeSeed Burning Variant
- Duplicate PomeSeed.tscn as PomeSeedBurning.tscn
- Add orange/red tint to sprite
- On contact, call `target.ApplyBurning(burnDebuffDur)` — same logic from Unity

### Week 2 Day 5: PlayerAgent + HUD + Integration Test

#### Task 4.7: Port PlayerAgent.cs

```
Source: Assets/Scripts/Characters/BaseCharacter/PlayerAgent.cs (320 lines)
Target: res://Characters/Base/PlayerAgent.cs
```

Key changes:
- `Instantiate(characterPrefab, position, rotation, parent)` → `characterPrefabScene.Instantiate<Pomegraknight>()` then `AddChild()`
- `Destroy(oldObj)` → `oldObj.QueueFree()`
- `CharacterController playerHUD` / `emotionTracker` → direct node references via `GetNode<>()`
- Character roster: store `PackedScene[]` instead of `GameObject[]`
- `FindObjectOfType<CameraController>()` → `GetTree().GetFirstNodeInGroup("CameraController")` or export reference

#### Task 4.8: Port PlayerHUDController.cs (minimal version)

For the prototype, implement only:
- HP bar display
- Ammo/Glow display
- Cooldown indicators for Shift and E
- Lives display

```
Source: Assets/Scripts/UI/PlayerHUDController.cs (263 lines)
Target: res://UI/PlayerHUDController.cs
```

Godot UI approach:
```
PlayerHUDController (CanvasLayer)
├── HPBar (TextureProgressBar)
├── AmmoLabel (Label)
├── ShiftCooldown (TextureProgressBar)
├── ECooldown (TextureProgressBar)
├── LivesLabel (Label)
└── Mugshot (TextureRect)
```

Key API mappings:
- `TextMeshProUGUI.text` → `Label.Text`
- `Image.fillAmount` → `TextureProgressBar.Value` (normalized 0-1)
- `Mathf.Max(0f, cooldown - (Time.time - lastUseTime))` → identical math

#### Task 4.9: Integration Test
1. Wire `P1_Agent` node in MainArena with:
   - `InputRouter` (playerID=1)
   - `ChannelSystem`
   - `PlayerHUDController`
   - `PlayerAgent` with Pomegraknight `PackedScene` in the roster
2. Run the scene
3. Verify: movement (A/D), jump (Space), basic attack (LMB — triggers 3-hit combo), Blush (Shift), Pome Seed Eruption (E)
4. Verify: HP display updates on damage, cooldowns display correctly
5. Verify: character dies at 0 HP, respawns after delay

---

## 5. Phase 3 — Game Systems (Week 3, Days 1-3)

> **Goal:** Match flow, scoring, difficulty scaling, enemies start spawning.

### Week 3 Day 1: GameManager + DifficultyManager

#### Task 5.1: Port GameManager.cs

```
Source: Assets/Scripts/Gameplay/GameManager.cs (313 lines)
Target: res://Gameplay/GameManager.cs
```

Key changes:
- `SceneManager.LoadScene()` → `GetTree().ChangeSceneToFile("res://Maps/MainArena.tscn")`
- `Application.Quit()` → `GetTree().Quit()`
- `TextMeshProUGUI` references → `Label` node references
- `OnGUI()` debug overlay → `Label` node in a `CanvasLayer` or remove entirely
- `RespawnRoutine` coroutine → async method
- `Destroy(gameObject)` → `QueueFree()`
- Add to `Autoload` singleton: Project Settings → Autoload → `GameManager.cs`

#### Task 5.2: Port DifficultyManager.cs

```
Source: Assets/Scripts/Gameplay/DifficultyManager.cs (162 lines)
Target: res://Gameplay/DifficultyManager.cs
```

- `TMP_Text` → `Label`
- C# events (`System.Action`) — identical, no change needed
- Add to `Autoload`

### Week 3 Day 2: BaseFoe + One Enemy Type

#### Task 5.3: Port BaseFoe.cs

```
Source: Assets/Scripts/Foes/BaseFoe.cs (467 lines)
Target: res://Foes/BaseFoe.cs
```

Use `RigidBody2D` as base node type (foes need physics for knockback + velocity impacts):
- `Rigidbody2D` → `RigidBody2D` (properties map directly: `LinearVelocity`, `AngularVelocity`)
- `Collider2D` → `CollisionShape2D` child
- `SpriteRenderer` → `Sprite2D` child, `spriteRenderer.color` → `_sprite.Modulate`
- `StartCoroutine(FlashOnHit())` → async
- Contact damage: connect `body_entered` signal
- Evolution: `transform.localScale` → `Scale`, same multiplier math
- `Destroy(gameObject)` → `QueueFree()`
- `Random.value` → `GD.Randf()`
- `Random.Range(min, max)` → `GD.RandRange(min, max)`
- `Instantiate(dropPrefab, pos, rot)` → drop scene instantiation

#### Task 5.4: Port CrabFoe as First Enemy

```
Source: Assets/Scripts/Foes/CrabFoe.cs (217 lines)
Target: res://Foes/CrabFoe/CrabFoe.cs
```

CrabFoe is the simplest enemy — ground patrol with edge detection:
- Patrol: move horizontally, flip at walls/edges
- Edge detection: `Physics2D.Raycast` → Godot `RayCast2D` node or `IntersectRay`
- Wall detection: same approach

CrabFoe.tscn:
```
CrabFoe (RigidBody2D)
├── Sprite2D
├── CollisionShape2D
├── WallCheck (RayCast2D, forward direction)
└── EdgeCheck (RayCast2D, downward from edge)
```

#### Task 5.5: Port FoeManager.cs

```
Source: Assets/Scripts/Foes/FoeManager.cs (253 lines)
Target: res://Foes/FoeManager.cs
```

Key changes:
- `InvokeRepeating(nameof(Tick), 1f, 1f)` → `Timer` node with `WaitTime=1`, `OneShot=false`, connect `timeout` signal to `Tick()`
- `Instantiate(foePrefab, point.position, Quaternion.identity)` → scene instantiation
- `Random.Range(0, spawnPoints.Length)` → `GD.RandRange(0, spawnPoints.Length)`
- Evolution queue: identical logic
- Boss subscription: connect to `DifficultyManager.OnBossPhase` C# event

### Week 3 Day 3: WonderPages + Damage Numbers

#### Task 5.6: Port WonderPage.cs + WonderPageCollector.cs

- WonderPage: `CircleCollider2D` trigger → `Area2D` with `body_entered` signal
- Collector: same logic, callback on page touch

#### Task 5.7: Port DamageNumberManager.cs

- Floating text that rises and fades → `Label` + `Tween`
- Object pooling: reuse Label nodes instead of instantiate/destroy

---

## 6. Phase 4 — Remaining Characters (Week 3 Days 4-5 + Week 4 Days 1-3)

> **Goal:** Pixolotl, PumpKing, Cleopastar all playable.

### Week 3 Day 4-5: Pixolotl

```
Source: Assets/Scripts/Characters/Pixolotl/Pixolotl.cs (690 lines)
```

Pixolotl is a ranged mage. Key systems to port:
- **Burst fire 6 projectiles via animation events** → timer-based or `AnimationPlayer` call_method tracks
- **PixelBubble** projectile (376 lines — bezier curve flight, wall bounce 4 hits) → `RigidBody2D` + manual bezier math
- **SOBRECARGA self-buff** → uses the buff system from CharacterController
- **RANIBOBER time rewind** → store position/HP history in a `Queue<(Vector2 pos, float hp, float time)>`
- **PapalPicadoGhost** (182 lines) → after-image VFX, simpler in Godot with `Sprite2D` copies + `Tween` fade

### Week 4 Day 1-2: PumpKing

```
Source: Assets/Scripts/Characters/PumpKing/PumpKing.cs (673 lines)
Source: Assets/Scripts/Characters/PumpKing/PumpKingHead.cs (372 lines)
Source: Assets/Scripts/Projectiles/RollingBall.cs (394 lines)
```

PumpKing is the most physics-heavy character — three states: Normal, RollingBall, Ghost.
- **RollingBall** → `RigidBody2D` with physics bounce, manual/auto detonate
- **Ghost Form** → free-flight mode (`isFreeFlying` in base), invulnerable (`isInvincible`)
- **Head detach** → separate `RigidBody2D` scene that spawns on BA, bounces, can be detonated
- **Shield stacking** → uses shield system from CharacterController base

### Week 4 Day 3: Cleopastar

```
Source: Assets/Scripts/Characters/Cleopastar/Cleopastar.cs (537 lines)
Source: Assets/Scripts/Projectiles/CleopastarStar.cs (849 lines)
```

Cleopastar has the most complex projectile management:
- **Star system**: List of active stars, each with states (Stationary/Gliding, Normal/Blackhole, Frozen)
- **CleopastarStar** is the largest single file (849 lines) — a state machine for each star projectile
  - Stationary: hovers at position, 0.5 m/s fall
  - Gliding: accelerates 12→30 m/s over 1.5s
  - Blackhole: pull radius 6m, 15 m/s force, contact triggers 4-tick damage sequence
  - Star platform: Cleo landing consumes a stationary Normal star in an immediate explosion
- **Glow generation**: shared ammo system (5-capacity, 1 Glow/1.5 s reload)
- **Shift volley reduction**: repeated Normal Gliding impacts on one target deal -35%, then -70%
- **Ult**: deferred

---

## 7. Phase 5 — Remaining Enemies & Hazards (Week 4 Days 4-5)

> **Goal:** All enemy types and environmental hazards working.

### Week 4 Day 4: Air Enemies + Tsunami

#### Task 7.1: Port DriftFoe + SeagullFoe
- DriftFoe: zero-gravity aerial base, random horizontal drift with vertical bob
- SeagullFoe: dive-bombs players, fires slowing poop projectiles
- `PoopProjectile` (62 lines) — straight line, slow debuff on hit

#### Task 7.2: Port Tsunami System
Four files to port: `Tsunami.cs`, `TsunamiManager.cs`, `TsunamiTrigger.cs`, `TsunamiZone.cs`
- Full-screen environmental hazard
- Cinematics: sky darkening → `CanvasModulate` with color tween
- Camera shake: already in CameraController as `ShakeOffset`
- Percentage-based damage: identical math
- Tsunami wave visual: `Sprite2D` sliding across screen

### Week 4 Day 5: Fire Hazard + Fatal Hazard + Jump-Through Platforms

#### Task 7.3: Port Hazards
- `FireHazard.cs` (91 lines) — `Area2D` with `body_entered` → apply burning
- `FatalHazard.cs` (91 lines) — `Area2D` with `body_entered` → instant kill
- `JumpThroughPlatform.cs` (88 lines) — Godot has built-in `one_way_collision` on `CollisionShape2D`
- `SeedTrap.cs` (39 lines) — simple triggered trap

---

## 8. Phase 6 — UI & Polish (Week 5 Days 1-5)

> **Goal:** Complete HUD, announcements, emotion bubbles, boss UI, split-screen.

### Week 5 Day 1: Full HUD

#### Task 8.1: Complete PlayerHUDController
- HP bar with smooth drain animation (`Tween`)
- Ammo display with color coding (low ammo = red)
- Skill cooldown radial indicators (`TextureProgressBar` with radial fill mode)
- Lives counter with heart icons
- Character mugshot on transformation
- Level indicator

#### Task 8.2: Port AnnouncementHUD
- "Player X Wins!" / "Draw!" / "Boss Phase!" text
- Slide-in animation with `Tween`
- Auto-hide after delay

### Week 5 Day 2: Emotion Bubble + Status VFX

#### Task 8.3: Port EmotionTracker + CharacterBubble
- World-space bubble above character
- Emoji/sprites for different states (hit, kill, collect, death)
- Fade in/out with `Tween`

#### Task 8.4: Port CharacterStatusVFX
- Color cycle on invincibility → `Tween` looping on `Sprite2D.Modulate`
- Shield visual → overlay sprite
- Burning visual → `GpuParticles2D` flame effect
- Icy visual → blue tint + particles

### Week 5 Day 3-4: Split-Screen + Boss HUD

#### Task 8.5: Split-Screen Support
- Use two `SubViewportContainer` nodes, each with its own `Camera2D`
- Each camera follows one player
- UI layers per viewport

#### Task 8.6: Port BossHUDController
- Boss HP bar at top of screen
- Boss name + phase indicator
- Appears/disappears with `Tween`

### Week 5 Day 5: Final Testing Pass
- Run full match: P1 vs P2, all characters playable
- Verify all skills work, cooldowns display
- Verify enemies spawn, evolve, drop items
- Verify WonderPages collect, trigger transformations
- Verify Tsunami triggers correctly
- Verify death/respawn cycle
- Verify difficulty level progression
- Performance check: maintain 60 FPS with all systems active
- Compare game feel to Unity version, tune physics values

---

## 9. Quick-Reference: API Migration Cheat Sheet

### Time
| Unity | Godot |
|---|---|
| `Time.time` | `Time.GetTicksMsec() / 1000.0f` |
| `Time.deltaTime` | `(float)delta` parameter |
| `Time.fixedDeltaTime` | `(float)delta` in `_PhysicsProcess` |
| `WaitForSeconds(n)` | `await ToSignal(GetTree().CreateTimer(n), "timeout")` |

### Math
| Unity | Godot |
|---|---|
| `Mathf.Atan2(y, x)` | `Mathf.Atan2(y, x)` |
| `Mathf.Rad2Deg` | `Mathf.RadToDeg(radians)` |
| `Mathf.Deg2Rad` | `Mathf.DegToRad(degrees)` |
| `Mathf.DeltaAngle(a, b)` | `Mathf.AngleDifference(a, b)` |
| `Mathf.Clamp(v, min, max)` | `Mathf.Clamp(v, min, max)` |
| `Mathf.Max(a, b)` | `Mathf.Max(a, b)` |
| `Mathf.Min(a, b)` | `Mathf.Min(a, b)` |
| `Mathf.Approximately(a, b)` | `Mathf.IsEqualApprox(a, b)` |
| `Vector2.right` | `Vector2.Right` |
| `Vector3.zero` | `Vector2.Zero` (or `Vector3.Zero`) |
| `Vector3.Lerp(a, b, t)` | `a.Lerp(b, t)` |
| `Random.value` | `GD.Randf()` |
| `Random.Range(min, max)` | `GD.RandRange(min, max)` |

### Physics
| Unity | Godot |
|---|---|
| `rb.linearVelocity` | `LinearVelocity` (RigidBody2D) or `Velocity` (CharacterBody2D) |
| `rb.AddForce(f, ForceMode2D.Impulse)` | `ApplyCentralImpulse(f)` (RigidBody2D) |
| `rb.gravityScale = 0` | `GravityScale = 0` |
| `Physics2D.OverlapCircle(pos, r)` | `PhysicsShapeQueryParameters2D` + `DirectSpaceState.IntersectShape()` |
| `Physics2D.OverlapBox(pos, size, angle)` | Same as above with `RectangleShape2D` |
| `Physics2D.IgnoreCollision(a, b)` | `CollisionObject2D.AddCollisionExceptionWith()` |
| `OnTriggerEnter2D(Collider2D)` | Connect `body_entered` signal or override `_OnBodyEntered()` |
| `OnCollisionEnter2D(Collision2D)` | Connect `body_entered` signal on `RigidBody2D` |

### Nodes & Objects
| Unity | Godot |
|---|---|
| `Instantiate(prefab, pos, rot)` | `scene.Instantiate<T>()` + configure + `AddChild()` |
| `Destroy(gameObject)` | `QueueFree()` |
| `Destroy(gameObject, delay)` | `Timer` node + `QueueFree()` on timeout |
| `GetComponent<T>()` | `GetNode<T>("path")` |
| `FindObjectsByType<T>()` | `GetTree().GetNodesInGroup("groupName")` |
| `gameObject.SetActive(false)` | `Hide()` or `ProcessMode = ProcessModeEnum.Disabled` |
| `transform.position` | `GlobalPosition` |
| `transform.localPosition` | `Position` |
| `transform.localScale` | `Scale` |
| `transform.parent` | `GetParent()` or `GetParent<T>()` |

### Rendering
| Unity | Godot |
|---|---|
| `SpriteRenderer.sprite` | `Sprite2D.Texture` |
| `SpriteRenderer.color` | `Sprite2D.Modulate` |
| `SpriteRenderer.flipX` | `Sprite2D.FlipH` |
| `Camera.main` | `GetViewport().GetCamera2D()` |
| `Camera.orthographicSize` | `Camera2D.Zoom` (inverted) |
| `Screen.width` | `DisplayServer.WindowGetSize().X` |
| `ParticleSystem` | `GpuParticles2D` or `CpuParticles2D` |

### Input
| Unity | Godot |
|---|---|
| `Input.GetKey(KeyCode.A)` | `Input.IsKeyPressed(Key.A)` |
| `Input.GetKeyDown(KeyCode.Space)` | `Input.IsActionJustPressed("jump")` |
| `Input.GetMouseButton(0)` | `Input.IsActionPressed("basic_attack")` |
| `Input.GetMouseButtonDown(0)` | `Input.IsActionJustPressed("basic_attack")` |
| `Input.mousePosition` | `GetViewport().GetMousePosition()` |
| `Gamepad.all` | `Input.GetConnectedJoypads()` |
| `gp.leftStick.ReadValue()` | `Input.GetJoyAxis(id, JoyAxis.LeftX/Y)` |

### UI
| Unity | Godot |
|---|---|
| `TextMeshProUGUI` | `Label` or `RichTextLabel` |
| `TMP_Text.text` | `Label.Text` |
| `Image.fillAmount` | `TextureProgressBar.Value` (0-100) |
| `Canvas` | `CanvasLayer` |
| `RectTransform` | `Control` nodes (built-in anchors/margins) |

### Debug / Misc
| Unity | Godot |
|---|---|
| `Debug.Log(msg)` | `GD.Print(msg)` |
| `Debug.LogWarning(msg)` | `GD.PushWarning(msg)` |
| `Debug.LogError(msg)` | `GD.PrintErr(msg)` or `GD.PushError(msg)` |
| `OnDrawGizmos()` | `_Draw()` (or `[Tool]` + `_Process`) |
| `#if UNITY_EDITOR` | `#if TOOLS` |
| `[ContextMenu("Name")]` | Add to `_GetConfigurationWarnings()` or use `[Tool]` |
| `Singleton` pattern | `Autoload` in Project Settings |

---

## 10. Testing Checklist Per Phase

### Phase 1 (Map + Camera + Input)
- [ ] Camera follows player smoothly
- [ ] Camera clamps to map bounds
- [ ] Camera shake works
- [ ] Keyboard input: WASD movement, mouse aim
- [ ] Gamepad input: left stick move, right stick aim
- [ ] All skill buttons register correctly
- [ ] Aim direction points from character to cursor

### Phase 2 (Pomegraknight)
- [ ] Character spawns at spawn point
- [ ] A/D moves left/right, sprite flips
- [ ] Space jumps, double-jump works
- [ ] Coyote time and jump buffering feel right
- [ ] Gravity matches Unity feel
- [ ] BA: 3-stage combo triggers, damage applied
- [ ] BA: movement penalty active during swings
- [ ] Combo resets after full reload
- [ ] Shift: Blush applies burning, fire VFX appears
- [ ] Shift: burning passive boosts combo damage 1.5x
- [ ] Shift: Fire Tornado triggers on next BA within 3s
- [ ] Fire Tornado: AoE damage ticks, push force works
- [ ] Fire Tornado: 40% damage reduction active
- [ ] E: 3 waves of seeds launch in cone
- [ ] Seeds: gravity-affected, per-wave hit tracking
- [ ] Burning seeds: apply burning debuff on contact
- [ ] HP bar updates on damage taken
- [ ] Character dies at 0 HP, respawns after delay
- [ ] Cooldown indicators for Shift and E
- [ ] Ammo bar shows combo stages

### Phase 3 (Game Systems)
- [ ] Match timer counts down
- [ ] Score increments on kills and page collects
- [ ] WonderPage spawns, collects, respawns
- [ ] Difficulty score accumulates over time
- [ ] Difficulty level increases at thresholds
- [ ] FoeManager spawns enemies on tick
- [ ] CrabFoe patrols, detects edges, flips
- [ ] Enemies take damage, die, drop items
- [ ] Evolution: enemies grow after survival time
- [ ] Damage numbers float and fade

### Phase 4 (All Characters)
- [ ] Pixolotl: burst fire, SOBRECARGA, RANIBOBER
- [ ] PumpKing: rolling ball, ghost form, head detach
- [ ] Cleopastar: star placement, gliding, blackhole
- [ ] All characters can damage each other
- [ ] Character transformation on WonderPage collect

### Phase 5 (Enemies & Hazards)
- [ ] DriftFoe: aerial drift pattern
- [ ] SeagullFoe: dive-bomb attack, slow projectiles
- [ ] Tsunami: full sequence (sky darken, wave, damage, shake)
- [ ] Fire hazard: applies burning on contact
- [ ] Fatal hazard: instant kill on contact
- [ ] Jump-through platforms work

### Phase 6 (UI & Polish)
- [ ] HUD: HP, ammo, cooldowns, lives all display
- [ ] Announcements: match end, boss phase, eliminations
- [ ] Emotion bubbles: show above characters on events
- [ ] Status VFX: shield glow, burn particles, icy tint
- [ ] Split-screen: both players visible
- [ ] Boss HUD: appears/disappears correctly
- [ ] 60 FPS stable with all systems active

---

## 11. Known Gotchas & Tips

### 11.1 Physics Feel
- **Godot's `CharacterBody2D` feels different from Unity's manual `Rigidbody2D` gravity.** Expect to tune `_gravity`, `_jumpVelocity`, `moveSpeed`, and `airControl` by ~10-20% to match the original feel.
- **Godot's `IsOnFloor()` is stricter than Unity's `OverlapCircle` ground check.** If the character "sticks" to walls or misses ground detection, increase the `FloorMaxAngle` (default 45°) or adjust the collision shape.
- **`MoveAndSlide()` handles collisions automatically.** You don't need to manually resolve overlaps like in Unity.

### 11.2 Animation Timing
- **Unity Animation Events run at specific frames.** Godot's `AnimationPlayer` has `call_method` tracks that fire at specific timestamps. If the combat feel depends on frame-precise hit detection, use timer-based callbacks (as in §4.2.12) instead — they're more reliable and easier to tune.
- **Godot's `AnimationPlayer.Play()` resets the track if called again.** For combo strings, make sure each slash animation is a separate animation (slash_1, slash_2, slash_3) rather than trying to seek within one long clip.

### 11.3 Coroutine Pitfalls
- **`async void` methods can't be cancelled** unless you use `CancellationTokenSource`. For skills that can be interrupted (Fire Tornado on death), always check `isDead` in the async loop.
- **`await ToSignal(GetTree().CreateTimer(n), "timeout")` creates a new timer each time.** For high-frequency patterns like the Fire Tornado tick loop, prefer a single reuseable `Timer` node.

### 11.4 Object References
- **Unity's `GetComponent<T>()` searches the current GameObject.** Godot's `GetNode<T>("path")` requires the node path. Use `@onready var _sprite = GetNode<Sprite2D>("Sprite2D")` at the top of the class for compile-time-like safety.
- **Unity Inspector references survive prefab instantiation.** Godot `[Export]` references in `PackedScene` work the same way — assign them in the editor and they persist.

### 11.5 Singleton / Manager Access
- **Unity: `GameManager.Instance`** → Godot: Add `GameManager.cs` to Autoload, then access via `GetNode<GameManager>("/root/GameManager")` or use a static `Instance` property set in `_Ready()`.
- **Autoloads are initialized before any scene's `_Ready()`.** They're the right place for singletons.

### 11.6 Object Pooling
- **Unity: `Instantiate`/`Destroy` are expensive.** Godot has the same issue. For projectiles, damage numbers, and VFX: create a pool of inactive nodes, activate/deactivate instead of instantiate/free.
- **Simpler approach for the prototype:** just instantiate/free. Optimize with pooling only if you see frame drops.

---

## 12. When to Involve a Human

Stop and ask the user:
- When the Unity scene layout isn't clear from code alone (open `MainArena.unity` in Unity to see platform positions, spawn point coordinates, camera setup)
- When sprite sheet slicing is needed (Godot's `SpriteFrames` vs Unity's Sprite Editor)
- When animation clip durations/timing need to be extracted from Unity (read `.anim` files or inspect Animation window)
- When game feel differs significantly after porting (movement, combat timing, knockback distances)
- When deciding on Godot 4.4 vs 4.5 features (the guide targets 4.4 LTS)
