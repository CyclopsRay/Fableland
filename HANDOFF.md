# HANDOFF — read this instead of the last session

Written 2026-11-27, at the end of a long multi-agent session (v0.11.1 → v0.11.8); updated
the same day for **v0.12.0** (zone 6 as a stage, realm laws), **v0.12.1** (the first two
zone-6 kits), **v0.12.2** (Māra's design; the dark leader settled), **v0.12.3** (Māra built:
his wheel and his kit, art in placeholder), **v0.12.4** (the audit's run-stopping bugs and
kit/GDD mismatches fixed, `FlowCheck`), **v0.12.5–v0.12.7** (the shell, events, small rules),
**v0.12.8** (the wonder items) and, on 2026-11-28, **v0.12.9** (recruitment and the walkable
shelter, merged from a parallel session), **v0.12.10** (the plantation and the enchanting
altar in the hub's room), **v0.12.11** (PumpKing's ultimate, the Black Prison, merged from the
other parallel session), **v0.12.12** (THE VOID's darkness — every item now has its behaviour)
**v0.12.13** (the owner's answers: the Black Prison's size rule, silenced items, each
fighter's own ult ring kept between fights) **v0.12.14** (the owner's style picks recorded), **v0.12.15** (the prison at 8 m; everything pushed), **v0.12.18** (the realm system designed with the owner — docs only; v0.12.16–17 are the art pilot's commits on its own branch) **v0.12.19** (BOSS PumpKing casts his ult, with the boss ring), **v0.12.20** (the realm core) **v0.12.21** (the Black Prison as a sub-realm: the arena's preloaded spaces, the camera and the window), **v0.12.22** (the art pilot merged: the art line, §0) **v0.12.23** (64 px per metre and the 1 m grid, landed from a parallel session) **v0.12.24** (Rika animation tried on Pixolotl: the tool and five clips, landed from another) **v0.12.25** (Pixolotl animated in the game: twelve clips) and **v0.12.26–27** (the owner's picks of 2026-11-29 recorded; a session on Opus for concept-to-game) **v0.12.28** (the owner's three yeses; pushed), **v0.12.29–30** (the mugshot sets; the stun clip) and **v0.13.0** (the Vanilla Kingdom's foes redrawn and animated; the milestone, pushed), then **v0.13.1** (the run map opens on the torn pages: the owner's "Yes, make it default") and **v0.13.2** (the Vanilla Kingdom's harbour town and castle sea wall, with live water: the `vk-kit` session's branch, landed; pushed), then **v0.13.3** (the main page and the save book as concepts: the `mainpage-concept` session's branch, landed; pushed) and **v0.13.4** (Testing mode under DEBUG: the `testing-mode` session's branch, landed; pushed), then **v0.13.5** (the title page, first playable) and **v0.13.6** (the save book and the look of Endless darkness, opened from the title page's zone 5), both pushed, and **v0.13.7** (zone 6 with nothing to continue opens the save book), then **v0.14.0** (v0.13 closed by the owner), then **v0.14.1–v0.14.8** (the map editor rework, the Vanilla Kingdom's art and its ten designed maps: §0a) and **v0.15.0** (v0.14 closed; §0 is where the next chat starts), then **v0.15.1** (GPT Image 2.5 through OpenAI's API, without Tripo: `Tools/openai_image/`, `Docs/Art/OpenAIImages.md`), then **v0.15.2–v0.15.9** (the protagonist pass: five sessions' kits, the field's tape, the review's fixes; §0a), then **v0.15.10–v0.16.10** (rounds 2 and 3, the numeric files and the dictionary; pushed; §0a), then **v0.16.11** (the owner's v0.17 brief: the editor, rule zones in fights, the HUD's skill labels, only walls block, the fountains bounce) and **v0.17.0** (the line closed; §0). **Replace this file at every hand-off:** it describes
*now*; `Migration.md` §0 describes history.

## 0. Start here — v0.22.15 (2026-12-16: Wulin's colour-ink maps landed; 望月楼 re-laid)

- **Where:** v0.22.14 (`60658761`) was on `main`, `LocalTimeScale` and origin. v0.22.15 is this note's commit, merged into
  `main` and `LocalTimeScale` and pushed on the owner's "push and merge" (2026-12-16). Check with `git log --oneline -1 main`
  and `git ls-remote origin main`.
- **Built:** GPT (Codex in the ChatGPT app) had built the three Wulin maps in the main checkout and committed nothing; its
  work is this commit's base, `Migration.md` §0, 0.22.15. On the owner's word, 望月楼 is re-cut and re-laid: every house
  is cut at one scale, every white gable faces west (the east bank's three are mirrored in the cutter), its landings are
  traced from the paint, the willow has its own air at the east end, and the map is 68 m wide. The new
  `WangyueCrossingCheck` proves the crossing over the arch: two jumps, never one.
- **Open, for whoever goes on with Wulin (GPT or a session):** 吟竹阁's and 怀松观's stretched pieces (listed in the
  changelog) want the same recut; each moves landings that GPT traced, so re-trace them and re-check those maps.
  `BambooTrial.*` in the main checkout is GPT's untracked scratch probe of the bamboo's rustle.
- **Open, the owner's:** their word on 望月楼's new look; the rest as in the v0.22.13 note below.

## 0. Start here — v0.22.14 (2026-12-14, the `game-start` session: the boss check at every frame pace)

- **Where:** v0.22.13 (`356bd9ee`, the boss check's two flaky lines) is **merged into `main` and `LocalTimeScale` and pushed** (the
  owner's "Merge and push", 2026-12-14). v0.22.14 is this note's commit, on branch `claude/game-start-difficulty-7c157d`. Whether it
  too is on `main` and origin, check with `git log --oneline -1 main` and `git ls-remote origin main`; **ask before each push**.
- **Built** (the owner's "Yes, fix them", the seven `BossFightCheck` lines that failed at a fixed pace of 4, 6 or 8 ticks a frame):
  six were the check's and now judge what they test on the right clock (three bosses' tells on the boss's own tell clock; BOSS
  PumpKing's ring by the frames' clock between frame edges; Pomegraknight's Blush cooldown in its cast's cue; a second Q two frames
  after the first). **The seventh was a game bug, mended in the game:** BOSS Cleopastar's vault (and BOSS Pixolotl's, the same line)
  let go of her legs in mid-air when its 0.8 s ran out and turned her back toward the wall, against `FOES.gdd` §8 ("on until she
  lands"); a vault under way now keeps her legs until she lands. `Migration.md` §0, 0.22.14; caveats in `fableland-headless-checks`
  (`timing.md`) and `fableland-foes-bosses`. `BossFightCheck` (772) passes at the usual pace and at every fixed pace from 1 to 8
  ticks a frame; eight deliberate breaks each fail it by name; all 40 checks green.
- **Open, engineering:** running every check at a fixed pace is still not the way (AudioCheck needs real time, one HudCheck line
  fails at 240, and the engine's C# bridge printed "Handle is not initialized" in 3 of 52 fixed-pace runs in v0.22.13); why the
  walk-out's count ran late in four old runs is still not established.
- **Open, the owner's:** as in the v0.22.13 note below (nothing new).

## 0. Start here — v0.22.13 (2026-12-14, the `game-start` session: the boss check made reliable)

- **Where:** v0.22.9–v0.22.12 (`25055ac8`: the ground point, the hub and its windows, a run's three hearts) are **merged into `main` and
  `LocalTimeScale` and pushed** (the owner's "Merge and push", 2026-12-14); the note below (v0.22.12) was written before that. v0.22.13 is
  this note's commit, on branch `claude/game-start-difficulty-7c157d`: the check only. Whether it too is on `main` and origin, check with
  `git log --oneline -1 main` and `git ls-remote origin main`; **ask before each push**.
- **Built:** BossFightCheck's two lines that failed now and then on a healthy build (BOSS Pomegraknight's fight on the Royal Garden; the
  Black Prison walk-out) now wait for a state instead of a time (`Migration.md` §0, 0.22.13; the headless-checks skill, `timing.md`). All
  40 checks green; BossFightCheck 765.
- **Learnt, and a tool:** a boss's fight differs from run to run because a brain decides in process frames. `--fixed-fps N` before the
  scene path fixes the pace (480, 240, 160, 120, 96, 80, 60: 1 to 8 physics ticks a frame): every measured line is then the same on
  every run, and BossFightCheck takes about 10 s instead of 54. Use it to tell a pace-dependent line from a broken build.
- **Open, engineering** (found by that sweep, not mended): `BossFightCheck` fails one line at 4 ticks a frame ("cleopastar's rules:
  cornered against a wall … she never got past them"), one at 6 ("black prison: Q on a full ring opened no prison") and seven at 8 (the
  list is in `timing.md`). None failed at the usual pace here; a busy machine could reach those paces. Two ways on, the owner's call:
  mend those probes one by one, or run the checks at a fixed pace (38 of 40 pass at 240 in 275 s; AudioCheck needs real time, one
  HudCheck line fails, and 3 of 52 fixed-pace runs printed "Handle is not initialized" from the engine's C# bridge).
- **Open, the owner's** (nothing new): a BOSS's timer is a fall like any other since v0.22.12; quitting or restarting a fight costs
  nothing; which crop's harvest is "random" (none is); a Blessing needs 1 stamina; the hub's looks are placeholders; the sails carry for
  ever whoever does not swim out; the fishing nets no longer slow walkers; and the older lists below (the short jump's height, the
  bosses' dial, the other Kingdom of Horror maps' trees).
- **Not established:** why the walk-out's count of ticks ran 3 to 5 ticks late in four runs (it is not the frame pace by itself; the
  probe no longer depends on the count, and its line now prints where the ticks went).

## 0. Start here — v0.22.12 (2026-12-14, the `game-start` session: a run's hearts)

- **Where:** branch `claude/game-start-difficulty-7c157d`: v0.22.9 `768727fe` (the ground point), v0.22.10 `b9d83415` (the hub), v0.22.11
  `a5d2a145` (its windows revised) and v0.22.12 (this note's commit: a run's hearts) on top of v0.22.8 `8acecdfd`, which is `main`,
  `LocalTimeScale` and origin. **Not merged, not pushed when written: ask**; check `git log --oneline -1 main` and `git ls-remote origin main`.
- **The owner's brief of 2026-12-14 is built:** 1 the tolerance (answered) · 2 three hearts, a fall returns to the map, Esc restarts
  (`Migration.md` §0, 0.22.12) · 3 the hub (0.22.10) and its windows as revised (0.22.11). Before it, the ground point (0.22.9). All 40
  checks green. The notes below that say point 2 is not started or in flight are older than this one.
- **Open, the owner's:** a BOSS's timer is now a fall like any other; quitting or restarting costs nothing; which crop's harvest is
  "random" (none is); a Blessing needs 1 stamina now; the hub's looks are placeholders; the sails carry for ever whoever does not swim out;
  the fishing nets no longer slow walkers; and the lists below (the short jump's height, the bosses' dial, the other Kingdom of Horror
  maps' trees).
- **Seen, not fixed:** BossFightCheck's line "her fight on The Royal Garden: in the fight she must slash, blush and spin (slash 0, blush 1,
  tornado 1)" is flaky: it failed once in this version's full run with no other check running, and passed alone right after (763). BOSS
  Pomegraknight's fight there goes one of two ways; the check should be made to hold either, or the fight made to repeat.

## 0. Start here — v0.22.11 (2026-12-14, the `game-start` session: the hub's windows revised)

- **Where:** branch `claude/game-start-difficulty-7c157d`: v0.22.9 `768727fe` (the ground point), v0.22.10 `b9d83415` (the hub) and v0.22.11
  (this note's commit: its windows revised) on top of v0.22.8 `8acecdfd`, which is `main`, `LocalTimeScale` and origin. **Not merged, not
  pushed when written: ask**; check `git log --oneline -1 main` and `git ls-remote origin main`.
- **Built:** every shelter window has a "?" by its title and no paragraph; at the fire a fighter is a button and a click gives a spirit;
  under a plantation slot stands its expected harvest (`Migration.md` §0, 0.22.11). All 40 checks green.
- **In flight when this was written:** the run's hearts, by an Opus agent on `worktree-agent-a3cb8b0737270e04d` (record
  `Docs/_handoff/fix-lives.md` on that branch), on top of v0.22.10. The owner's rule (2026-12-14): a run begins with 3; "if the player is
  killed during the fight and there still remain hearts, it will be returned to the last position of the map and the stamina to reach this
  point is returned (as if everything related to this fight didn't happen, but the player lose a heart. The player can also esc and restart
  the level, which will not cost a heart." A later note says what became of it.
- **Open, the owner's:** which crop's harvest is "random" (none is today); a Blessing needs 1 stamina now; the hub's looks are placeholders;
  the sails carry for ever whoever does not swim out; the fishing nets no longer slow walkers; and the lists below.

## 0. Start here — v0.22.10 (2026-12-14, the `game-start` session: the hub)

- **Where:** branch `claude/game-start-difficulty-7c157d`: v0.22.9 `768727fe` (the ground point) and v0.22.10 (this note's commit: the hub)
  on top of v0.22.8 `8acecdfd`, which is `main`, `LocalTimeScale` and origin. **Not merged, not pushed when written: ask**; check
  `git log --oneline -1 main` and `git ls-remote origin main`.
- **The owner's brief of 2026-12-14** (verbatim in `Docs/_handoff/fix-hub.md`): 1 the tolerance in pixels (answered) · 2 "When the game just
  begin the player should have 3 lifes" · 3 the transportation hub. **Point 3 is built** (`Migration.md` §0, 0.22.10). All 40 checks green.
- **Point 2 is NOT started.** A run is permadeath today and its HUD shows one heart (`Docs/NODES.gdd` §2.2, `Docs/HUD.gdd` §4). The owner was
  asked what losing a life does (respawn in the same fight, my suggestion, or back to the map) and had not answered when this was written.
  Planned otherwise: a stock of 3 for the whole run, saved the moment a life is lost, no refill, the starting number in `Shared/Story.json`
  so that a story can give fewer; `GameManager`'s death branch, `RunState`, the HUD's hearts, the run's checks.
- **Open, the owner's:** a Blessing needs 1 stamina now; the hub's looks are placeholders; the sails carry for ever whoever does not swim
  out; the fishing nets no longer slow walkers; and the lists below.

## 0. Start here — v0.22.9 (2026-12-14, the `game-start` session: the ground point)

- **Where:** branch `claude/game-start-difficulty-7c157d`; v0.22.9 is this note's commit, on top of v0.22.8 `8acecdfd` (which is `main`,
  `LocalTimeScale` and origin). **Not merged, not pushed when written: ask**; check `git log --oneline -1 main` and `git ls-remote origin main`.
- **Built:** a body is in a soft volume while its ground point is inside it (the owner's rule, for every soft volume: `Migration.md` §0,
  0.22.9). **It supersedes the "Keep as built" recorded in v0.22.8**: on the windmill a fighter stands on the balcony while no sail covers
  the spot under its feet, and a sail that does takes it and carries it round. All 40 checks green.
- **The owner's next brief** (2026-12-14, verbatim in `Docs/_handoff/fix-hub.md` on its branch): 1 the tolerance in pixels (answered: a lip
  0.125 m = 8 world px, a ceiling corner 0.2 m = 12.8 world px; Sifu Pangda's dash and PumpKing's Soul Form get neither) · 2 "When the game
  just begin the player should have 3 lifes" · 3 the transportation hub: a sign on stations that cost stamina, the campfire gives three fire
  spirits to hand out, the ship gets a whetstone and an anvil, a hub has a 50 % chance of a chest, the plantation shows slots in a row.
  **Point 3 is finished on `worktree-agent-aa14abcf4ad6531f3`** (to be merged as the next version). **Point 2 is not started:** a run is
  permadeath today and shows one heart; the owner was asked what losing a life does (respawn in the same fight, or back to the map) and had
  not answered when this was written.
- **Open, the owner's:** the sails carry for ever whoever does not swim out; the fishing nets no longer slow walkers; Cleopastar's star at
  1.5 m; and the lists below (the short jump's height, the bosses' dial, the other Kingdom of Horror maps' trees).
- **Seen, not fixed:** BossFightCheck's line "her fight on The Royal Garden: … slash 0" fails when other Godot runs load the machine and
  passes alone (BOSS Pomegraknight's fight there goes one of two ways).

## 0. Start here — v0.22.8 (2026-12-14, the `game-start` session: wrap-up)

- **Where:** v0.22.4–v0.22.7 (`a5402d44`: the owner's seven "several new bugs" points, all built; `Migration.md` §0) are **merged into `main`
  and `LocalTimeScale` and pushed** (the owner's "Merge and push", 2026-12-14). v0.22.8 is this note's commit, docs only, on branch
  `claude/game-start-difficulty-7c157d`: whether it too is on `main` and origin, check with `git log --oneline -1 main` and
  `git ls-remote origin main`. The note below (v0.22.7) was written before the merge: its "not merged, not pushed" is out of date; the rest
  of it stands. All 40 checks were green on `a5402d44`.
- **Decided since:** the windmill's balcony stays as the overlap rule leaves it (the owner, 2026-12-14: "Keep as built";
  `Docs/MapObjects.gdd` §7a). Item 1 of the list below is closed: do not make the balcony calm.
- **Still open, the owner's:** the short jump's height (a quick click is 0.65–0.72 of the jump, an instant tap 0.6; never played in a
  window); the bosses' dial numbers; the other Kingdom of Horror maps' trees (floating roots; `kh.tree_root_bed` under each would fix them);
  the tsunami's wind and the lifeguard tower's roof under the safe line; the plants' looks and numbers; the foes' ranges; the Hollow Yard's
  sooner flood. Each agent's record under `Docs/_handoff/fix-*.md` lists its own choices.
- **Ask before each push**: an approval covers the push it was given for.

## 0. Start here — v0.22.7 (2026-12-14, the `game-start` session: the owner's seven new points, all built)

- **Where:** branch `claude/game-start-difficulty-7c157d`: v0.22.4 `9b89455` (the short jump, the foes' variety, the haunted plants), v0.22.5
  `6af72ef` (the bosses' wish to attack), v0.22.6 `eb8b2da0` (the Hollow Yard) and v0.22.7 (this note's commit: the tsunami, the overlap rule)
  on top of v0.22.3 `ec333ea`, which was `main`, `LocalTimeScale` and origin when this was written. **Not merged, not pushed: the owner has
  not said so for this round** (their "then merge and push" covered the eight points before it). Ask before either; check `git log --oneline
  -1 main` and `git ls-remote origin main` rather than trusting this line.
- **Built** (`Migration.md` §0, 0.22.4 to 0.22.7; the brief is quoted in the v0.22.4 note below): all seven points. All 40 checks green.
  Every agent's record is in `Docs/_handoff/fix-*.md` (feel, vines, boss, yard, tsunami, overlap), each with its own list of choices.
- **Open, the owner's, most telling first:**
  1. **The windmill's balcony:** by the overlap rule the sails, drawn in front, take a fighter off the balcony's middle. If it should hold,
     change the windmill's data (sail shapes that start past the balcony, or an order override), not the rule.
  2. **The short jump:** only a release on the very next tick is 0.6 of the jump; a quick click is 0.65–0.72. A "how long a press still counts
     as a tap" number would bring it back to 0.6. Never played in a window.
  3. **The bosses' dial:** every number is a first guess from headless fights against a player who stands still.
  4. **The other Kingdom of Horror maps' trees** still stand on a 2 m mound with their roots in the air (the Hollow Yard's is fixed):
     `kh.tree_root_bed` can be laid under each, and KhMapsCheck's `Rooted` would hold it there.
  5. The tsunami's wind (it pushes fighters off perches) and the lifeguard tower's roof under the safe line; the four plants' looks, names
     and numbers; the foes' ranges; the Hollow Yard's sooner flood (22.9 s, was 26.8 s).
- **Seen, not fixed** (older than this round; nothing fails): SeagullCheck's log has "Can't change this state while flushing queries"
  (`PoopProjectile.OnBodyEntered` adds a `PoopHazard` in a physics callback); CleopastarCheck's has 85 "Parameter "t" is null"
  (`CleoDuatMirror.KeepEdges` reads a texture headless). RunWalkCheck aborted once at engine shutdown in two agents' runs (exit 134,
  "mutex lock failed", after printing OK; also on a branch without this round's changes); it did not in the lead's four runs.
- **Usage, for pacing:** this round took about a 5-hour window and a half and some 20 points of the weekly Fable limit (lead, the plants'
  agent, the yard's agent); the four Opus agents did the code. The weekly Fable limit stood near 90 % at the end (2026-12-14).

## 0. Start here — v0.22.6 (2026-12-14, the `game-start` session: the owner's seven new points, five built)

- **Where:** branch `claude/game-start-difficulty-7c157d`: v0.22.4 `9b89455`, v0.22.5 `6af72ef` and v0.22.6 (this note's commit: the Hollow
  Yard) on top of v0.22.3 `ec333ea`, which is `main`, `LocalTimeScale` and origin. **Not merged, not pushed: the owner has not said so for this
  round.** Ask before either.
- **Built so far** (`Migration.md` §0, 0.22.4 to 0.22.6; the brief is quoted in the v0.22.4 note below): points 3, 4, 5, 6, 7. All 38 checks green.
- **Still to merge when this was written:** point 1, the tsunami, finished on `worktree-agent-af88a50ea158480a7` (record
  `Docs/_handoff/fix-tsunami.md` on that branch); point 2, the overlap rule, being built on `worktree-agent-ae5b2bcff3909725e`. Both are on
  top of `ec333ea`. A later note says what became of them.
- **Open, the owner's:** the Hollow Yard's look and its sooner flood; the other Kingdom of Horror maps' trees (same floating roots, not
  touched); the bosses' dial; the jump under the hand; the plants; the foes' ranges; and the lists below.

## 0. Start here — v0.22.5 (2026-12-14, the `game-start` session: the owner's seven new points, four built)

- **Where:** branch `claude/game-start-difficulty-7c157d`; v0.22.4 `9b89455` (the short jump, the foes' variety, the haunted plants) and v0.22.5
  (this note's commit: the bosses' wish to attack) on top of v0.22.3 `ec333ea`, which is `main`, `LocalTimeScale` and origin. **Not merged, not
  pushed: the owner has not said so for this round.** Ask before either.
- **Built so far** (`Migration.md` §0, 0.22.4 and 0.22.5; the brief is quoted in the v0.22.4 note below): points 3, 5, 6, 7. All 38 checks green.
- **In flight when this was written** (agents in their own worktrees `.claude/worktrees/agent-<id>`, branches `worktree-agent-<id>`, each with
  a record `Docs/_handoff/fix-<topic>.md` on its branch; a later note says what became of them): point 1, the tsunami
  (`worktree-agent-af88a50ea158480a7`) and point 2, the overlap rule (`worktree-agent-ae5b2bcff3909725e`), both on top of `ec333ea`; point 4,
  the Hollow Yard (`worktree-agent-a53a8da9898b6cba8`), on top of v0.22.4.
- **Open, the owner's:** the dial's numbers and how the bosses' rests feel by hand; the jump under the hand; the four plants' looks, names,
  spans and numbers; the foes' ranges; and the lists below.
- **Seen, not fixed** (not this round's work): a gull's poop pool is added during a physics callback and Godot logs "Can't change this state
  while flushing queries" (`Hazard._Ready` from `PoopHazard`; SeagullCheck's log, nine times; nothing fails).

## 0. Start here — v0.22.4 (2026-12-13, the `game-start` session: the owner's seven new points, three built)

- **Where:** branch `claude/game-start-difficulty-7c157d`; v0.22.4 is this note's commit, on top of v0.22.3 `ec333ea` (which is `main`,
  `LocalTimeScale` and origin). **Not merged, not pushed: the owner has not said so for this round** (their "then merge and push" covered the
  eight points before it). Ask before either.
- **The owner's brief** (2026-12-13, "several new bugs"): 1 the tsunami's look and function · 2 a moving soft volume makes the player tremble
  (the windmill's balcony as a sail passes): the block drawn in front decides · 3 foes of slightly different speed and size · 4 the Hollow
  Yard (the tree off the ground, something stops high lava, the middle pillar shorter than the sides, machinery under the side ones) · 5
  haunted plants of several heights, each with its own animation · 6 bosses attack too eagerly: a measure and a dial by story, level and day,
  and PumpKing throws one pumpkin with a small angle · 7 the short jump's feel · 8 simple work to Opus agents, art to Fable agents.
- **Built in v0.22.4** (`Migration.md` §0): points 7, 3 and 5. All 37 checks green.
- **In flight when this was written** (each an agent in its own worktree under `.claude/worktrees/agent-<id>`, on a branch
  `worktree-agent-<id>`, with a record `Docs/_handoff/fix-<topic>.md` on that branch; a later note says what became of them):
  point 6 is finished on `worktree-agent-abfd8b62a7fa117d6` (`fix-boss.md`; to be merged as the next version); point 1 on
  `worktree-agent-af88a50ea158480a7` and point 2 on `worktree-agent-ae5b2bcff3909725e` are being built on top of `ec333ea`; point 4 starts
  on top of v0.22.4.
- **Open, the owner's:** the jump under the hand (a quick click is now 0.65–0.72 of the jump, not 0.6: a tap window is one number away); the
  four plants' looks, names, spans and numbers; the foes' ranges; and v0.22.3's list below.
- **Usage, for pacing:** the weekly Fable limit stood at 76 % when this was written (2026-12-13 evening); Opus agents did the code, one
  Fable agent the plants (about 660k tokens).

## 0. Start here — v0.22.3 (2026-12-13, the `game-start` session: the owner's eight points, all built)

- **Where:** branch `claude/game-start-difficulty-7c157d`. v0.22.1 `fe95c89`, v0.22.2 `b391436` and v0.22.3 (this note's commit) hold the
  owner's eight-point brief of 2026-12-13; on their word ("then merge and push") the branch is merged into `main` and `LocalTimeScale` and both
  are pushed right after this commit. Verify with `git log --oneline -1 main` and `git ls-remote origin main` rather than trusting this line.
- **Built:** 1 DBG collision boxes · 2 the jump by hold · 3 the birds · 4 every map's goal places checked (and goal objects no longer stack) ·
  5 Practice opens on a list of battles · 6 movement tolerance · 7 the dragon's tail and "Hits restart the 10 s" · 8 the editor's Playtest (no
  death, statistics, a puppet). `Migration.md` §0, 0.22.1 to 0.22.3. All 36 checks green.
- **Open, the owner's** (each agent's record under `Docs/_handoff/exp-*.md` lists its own choices):
  1. The jump's and the tolerance's feel: checked headless, never played in a window.
  2. Gulls on the Vanilla Kingdom maps fly at cloud height (their nests are in the sky): a nest height per map in the builder.
  3. Map static bodies are on the Player layer as well as Ground or Platform (found by the collision overlay; not changed).
  4. The eleven practice battles' teams and builds are first guesses; none was played to its end.
  5. `vk_windmill_hill`: four still places for a level-5 Destroy's five objectives; the other goal judgment calls in `exp-goals.md`.
  6. The Playtest shows no HP of its own; the puppet, the window and the overlay's legend are placeholders.
  7. v0.22.0's list (the stories' rules, the ship's lane) further down.
- **How it was built, for pacing:** six agents at once ran out of a 5-hour window during set-up; three at a time worked. Opus agents work from
  the Agent tool here (`model: "opus"`). A check that taps the player's own Jump key now gets the low jump: hold it.

## 0. Start here — v0.22.2 (2026-12-13, the `game-start` session: seven of the owner's eight points)

- **Built since v0.22.1** (`Migration.md` §0, 0.22.2): point 5 (Practice opens on a list of preset battles) and point 8 (the map editor's
  Playtest: no death, a statistics window, a training puppet), by two Opus agents. All 35 checks green. v0.22.1 is `fe95c89`.
- **Still to come:** point 4 (check each map's goal places), by a third Opus agent; then, on the owner's word ("then merge and push"), everything
  is merged into `main` and `LocalTimeScale` and pushed. If a later note does not say so, check `git log` and `git ls-remote origin main`.
- **Usage:** Opus agents work in this app (`model: "opus"` on the Agent tool reached `claude-opus-5-5`); three of them used one 5-hour window.

## 0. Start here — v0.22.1 (2026-12-13, the `game-start` session: five of the owner's eight points)

- **Where:** branch `claude/game-start-difficulty-7c157d` (worktree `.claude/worktrees/game-start-difficulty-7c157d`). v0.22.0 `e20c9a5` is
  committed and merged locally into `main` and `LocalTimeScale` (the owner's "Yes, merge"; not pushed: origin is at v0.21.2). **v0.22.1 is this
  note's commit** (until the owner says to commit, that worktree's working tree holds it); not merged, not pushed.
- **The owner's brief** (2026-12-13, eight points): 1 DBG shows every collision box in the map creator's colours · 2 a tap jumps 0.6 of the full
  height · 3 birds at different heights, not colliding, turning round at edges and obstacles · 4 check each map's goal places · 5 Practice opens on
  a list of preset battles · 6 moving and jumping tolerance · 7 the dragon's tail's hitbox, and its cooldown · 8 the playtest: no death, a
  statistics window, a puppet. Their answers the same day: the dragon, **"Hits restart the 10 s"**; point 8 is **the map editor's Playtest** only.
- **Built** (`Migration.md` §0, 0.22.1): points 1, 2, 3, 6, 7. All 34 checks green.
- **Not built: points 4, 5, 8.** Three agents were started for them and stopped by the usage limit during set-up, with no changes; their worktrees
  (imported, at `e20c9a5`) are `.claude/worktrees/agent-a9cddbb0f7bbbb3b9` (map goals), `agent-a774608c3f0e79849` (practice presets) and
  `agent-ad77acc132537b3c7` (playtest). Their briefs are in the session's transcript; a new session can simply do the three points afresh.
- **Usage, so the next session paces itself:** three agents and the lead used a whole 5-hour window and about 16 points of the weekly Fable limit
  for points 1, 2, 3 and 6. Run agents three at a time at most, and expect the last three points to cost about as much again.
- **Open, the owner's:** the jump's feel (not played in a window); gulls at cloud height on the Vanilla Kingdom maps; the Player layer on map
  static bodies; each agent's choices (`Docs/_handoff/exp-dbg.md`, `exp-move.md`, `exp-birds.md`); and v0.22.0's list below.

## 0. Start here — v0.22.0 (2026-12-13, the `game-start` session: a story, a ship, the map first, pointers, the BOSS's look, a Practice icon)

- **Where:** branch `claude/game-start-difficulty-7c157d` (worktree `.claude/worktrees/game-start-difficulty-7c157d`), cut from local
  `main` v0.21.5 `926fa7a`. The commit that carries this note is v0.22.0 (until the owner says to commit, that worktree's
  working tree holds it). **Not merged into `main`, not pushed: both on the owner's word.** Origin is still at v0.21.2 `41f776f`
  (v0.21.3–v0.21.5 are local).
  Record: `Docs/_handoff/game-start.md`.
- **The owner's brief** (2026-12-13, six points, verbatim in the record §1): the game's start (choose where to embark, a ship that is a
  shelter with a chest of 1 of 3 items, Team Build and an enchant; "don't hard code those options"); the difficulty as "This is a story
  about" (friendship / adventure / tribulation / catastrophe / annihilation) before the starting realm, with a left arrow back; always
  enter on the map, a fight in progress is not saved; a pointer at the screen's edge to a goal off the screen, and to the BOSS; the BOSS's
  mugshot flipped to face left and darker; "where is our practice mode?" — then **"Yes, add it"** to a Practice icon.
- **Built** (`Migration.md` §0, 0.22.0): `NODES.gdd` §11 (the story and the ship) and §7.5 (map first; a save never holds a fight);
  `HUD.gdd` §7 (pointers) and §3 (the boss's look); `MainPage.gdd` §5 (the Practice icon) and "Starting a new game" (the story step);
  `MapGDD.md` §6a (the ship on the map). New check: `res://Scenes/Run/GameStartCheck.tscn`.
- **Two bugs fixed on the way:** a hub or event node the VOID took that night never flickered and was never warned about; a shelter's
  lantern or Blessing never gave the VOID's warning at all. One rule now (`VoidSchedule.IsFlickering`, `RunState.GroundFallsTonight`).
- **Open, the owner's** (the record §5; `NODES.gdd` §11.4):
  1. Adventure gives **one item, not chosen** (`chestChoices` 1). "No starting item" is `chestChoices` 0.
  2. Tribulation is adventure **and** no enchantment (a ladder); catastrophe and annihilation are tribulation for now.
  3. The chest's pool: FanChen's Heart, Yukai's Rope, the Forgotten Kashaya, Pome's Bravery, DD, Pixolotl's Feather; the seed deals three.
  4. The very first game is asked its story too, then starts in the Vanilla Kingdom.
  5. The ship's room opens by itself after the landing; it has a lantern and no Blessing; the step ashore is a fight.
  6. A fight quit undecided returns the run to before the step in (place, stamina, HP). A fall cannot be quit out of.
  7. Only realm bosses' bodies are shaded (zone 6's keep their colours); every boss's face is.
  8. Slaughter marks a wave's last three foes; a whole wave is not marked.
  9. The stories' words and lines are the owner's five words and my three lines ("You can change for other better words").
  10. A known rough edge: the ship's lane ashore never leaves its land, but about 1 landing in 15 crosses a road and 9 of 4,206
      (600 maps) run over another town's pin. The cure is a lane with a bend, or leaving such a town unringed.
- **Art placeholders** (`// NOTE(art)`): the ship on the map (a cut-paper boat), its room's hull and stations, the sea chest's inside, the
  pointers' chips, the Practice icon (two crossed swords), the BOSS's shade (until the shader).
- **Checks:** all 31 green on the final build; 58 deliberate breaks, each caught. Pictures of every screen were sent to the owner.
- **Next:** the owner's call. Candidates from the brief's own words: the harder stories' rules ("the buffs will be less" — a key in
  `Shared/Story.json` and its reader), the BOSS's shader, the ship's art.

## 0. Start here — v0.21.5 (2026-12-13, the `realm-bosses` session: wrap-up; the realm-boss line pauses)

- **Where:** `main` and `LocalTimeScale` are at v0.21.4 `dd4bf30` (BOSS Cleopastar), fast-forwarded on the owner's
  "Merge" (2026-12-13). Origin is at v0.21.2 `41f776f`: v0.21.3 and v0.21.4 are not pushed (the owner chose "Merge"
  over "Merge and push" twice; push on their word). This hand-off is v0.21.5 on `claude/sad-goldstine-d02ccc`.
- **The owner's call on BOSS Sifu Pangda:** "Not now. BOSS Sifu use a default BOSS for now, that character needs rework. Let's wrap up here." The Banboo Maze keeps the stand-in
  BOSS PumpKing at its 4-1, as it already did (no realm boss row; `BossTable.ForWorld` falls back to `StandIn`), and
  beaten there he brings Sifu Pangda. Nothing in the game changed. Sifu Pangda needs a rework before he gets a boss
  (`Sifu Pangda.gdd`'s status line). Record: `Docs/_handoff/realm-bosses.md` §10.
- **Open, the owner's:** the realm bosses' notches chosen by the rule (Blush every 7 s, RANIBOBER every 10 s, the Eye
  of Ra every 8 s), BOSS Cleopastar's `decreeMinStars` 1, Blush's +20 % speed (GDD, not kit), BOSS Pomegraknight
  always opening with Blush.
- **Next:** nothing queued on this line; the owner picks.

## 0. Start here — v0.21.4 (2026-12-13, the `realm-bosses` session: BOSS Cleopastar)

- **v0.21.4, BOSS Cleopastar: Starland's 4-1 is fought against its own hero** (on the owner's "Do Pixolotl next, then
  Cleopastar"; record `Docs/_handoff/realm-bosses.md` §9; `FOES.gdd` §8.3d, `Cleopastar.gdd` v3.3). **Committed on
  `claude/sad-goldstine-d02ccc`, on v0.21.3; merged into `main` and `LocalTimeScale` on the owner's "Merge"
  (2026-12-13), not pushed.**
  - **Her notch is my choice by the rule, the owner's to change:** the Eye of Ra every 8 s (the hero's 12), in
    `Data/Balance/Bosses/Cleopastar.json`. The rest is the rule: 540 HP, ×0.6, poise 0.4 / 0.25, PumpKing's ring,
    1.5 ×, 5.6 m/s. Her Decree fires with one star of hers at rest (`decreeMinStars` 1, measured: two seldom rest at
    once).
  - **She snipes:** she keeps the player between 7 and 18 m, throws a star at where they will be, sends a star that
    missed back with Nut's Decree, makes a sun of a star resting by them and flares it when they are in its grip, and
    with a full ring opens the Duat Gate at them and dives in: inside, she lays lasers through her way out at them;
    out, a white hole and her five stars.
  - **Kit changes:** her stars, sun, blackhole and white hole take their thrower's side (a player's Cleopastar never
    adopts the boss's stars, sun or hole); her sun cannot execute the player. Her row opens the Duat, so the arena
    builds it before the fight (it was built at her first gate, a hitch, until the pictures showed it).
  - **A check she outdated:** RecruitShelterCheck pinned Starland's 4-1 to the stand-in; it now expects her there.
    `NODES.gdd` §4.5 names the realm bosses (the stand-in beaten in the Banboo Maze brings Sifu Pangda).
  - **Pictures sent:** `Docs/_handoff/realm-bosses/boss_cleopastar_{moments,duat,mirror}.png`.
  - **Checks:** all 30 green on the final build: BossFightCheck 761 (16 bosses), RecruitShelterCheck 422, RunWalkCheck
    2074 (one fewer: Starland's capital is its own hero's), BalanceCheck 263 (40 files), DictionaryCheck PASS (2853),
    the other 25 as at v0.21.3; both of her realm row's mutants fail by name; build 0 warnings, 0 errors.
  - **Next:** BOSS Sifu Pangda waits for his rework (the owner, 2026-12-13; v0.21.5, above).

## 0. Start here — v0.21.3 (2026-12-13, the `realm-bosses` session: the two lines merged)

- **Where:** `main` and `LocalTimeScale` at v0.21.3, merged on the owner's "Merge" (2026-12-13): the realm-bosses
  line (v0.19.3, BOSS Pixolotl, branch `claude/sad-goldstine-d02ccc`) with the dynamic-water line (v0.20.0–v0.21.2,
  the liquids' looks and the foreground, merged and pushed at v0.21.2). **Not pushed: origin is at v0.21.2; the push
  waits for the owner's word.** `Migration.md` §0 has the entry; the two lines' own sections follow, newest first.
- **The merge:** only text conflicted (the version trio, `Migration.md` §0, this section, `00-OVERVIEW.md` §2's date
  line, the top of a skill's caveats file); no code. Checks: build 0 warnings, 0 errors; all 30 headless checks exit 0
  on the merged tree (scratch HOME; the tree's fingerprint the same before and after the run): BossFightCheck 686 (15
  bosses), StatusCheck 98, BalanceCheck 258 (39 files), DictionaryCheck 2778 PASS, CleopastarCheck 68, HudCheck 124,
  MainPageCheck clean, PixolotlAnimCheck 264, PixolotlKitCheck 75, PomeCheck 27, SaveBookCheck 116, AudioCheck 1272,
  FeedbackCheck 248, VfxCheck 1879, SoulCheck 72, LavaTrapCheck 71, LiquidCheck 42, LiquidLabCheck 52,
  ColliderStudioCheck 27, ForegroundCheck 532, KhMapsCheck 3391, MapContentCheck 5117 (565 tile kinds),
  ObjectEditorCheck 111, ObstacleCheck 332, FlowCheck 100, RealmCheck 44, RecruitShelterCheck 421, RunWalkCheck 2075
  (7 worlds), Zone6Check 115, TestingCheck 90.
- **Next:** BOSS Cleopastar (Starland) as v0.21.4, on the owner's "Do Pixolotl next, then Cleopastar" (above).

## 0. Start here — v0.21.2 (2026-12-12, the `dynamic-water` session: Windmill Hill's real slopes)

- **Where:** the same branch, `claude/dynamic-water-surface-360297` (worktree
  `.claude/worktrees/dynamic-water-surface-360297`), seven commits on `main` at v0.19.2. **Merged and pushed at
  v0.21.2 on the owner's "Merge and push".** `Migration.md` §0 has the entry.
- **What it is:** the owner's answer to v0.21.1's open question ("Yes, real slopes"). Windmill Hill is its
  blueprint's hill: a flat foot each side, slopes of 1 in 2, a plateau at 6 m — no step left in it. Raised ground
  can now carry a sloped top: ground that climbs without a wall is ONE face from foot to foot, the pile's strip
  cut along the ground's line, a crest of its own sunlit top on that line, and a root over the seam with the pile
  under the walking line (so the foot's walking line runs into the hill and no bright line runs under it).
  Design: `RealmStyleBible.md` §2.9 ("A hill is one mass"); engine: `MapCreation.gdd` §1.3 ("Raised ground that
  slopes is one mass"); the map: `VanillaKingdomMaps.gdd` H1 ("As built").
- **What moved on the hill:** the huts and pines (a pine at each slope's foot, a hut before its outer roots), the
  cypresses (1 m in from the plateau's edges), the spawn (the west slope's foot, x 7), the east respawn, and the
  hay cart: from the old east terrace to the east slope's foot, before the hut. The crab nests are on the slopes.
  Everything else stands where it stood; the other nine maps are byte for byte the same.
- **Two things every later map needs to know** (both found by walking a real fighter over the hill, neither by
  a picture): (1) **a body on a slope is drawn on it** — `SlopeStance`, held by every fighter and foe, lowers a
  body's sprites to the ground under the middle of its base (its box rests on one corner there; drawn as it
  collides it floats). Only the picture moves. (2) **a thing with a top to stand on is never turned**: its
  one-way top turns with it, and tilted it is a wall for whoever walks up into its low end. `ObjectMap.place`
  refuses it; the editor still lets a hand turn one (not guarded there).
- **Also fixed:** the first tier over a walking line showed the apron's own stones (v0.21.1, Windmill Hill and the
  Royal Garden): a band of tiers now starts one step along its strip.
- **To see it:** Windmill Hill (`MapScreenshot.tscn -- --out=/abs/dir --map=vk_windmill_hill`, four views; add
  `--film=330 --every=6 --walk=east` to watch a live fighter walk it).
- **Checks at this commit:** build 0 warnings, 0 errors; all 30 headless checks exit 0 on the committed tree
  (scratch HOME; the tree's fingerprint the same before and after the run): BossFightCheck 618 (14 bosses),
  StatusCheck 98, BalanceCheck 253 (38 files), DictionaryCheck 2705 with no error, CleopastarCheck 68, HudCheck
  124, MainPageCheck clean, PixolotlAnimCheck 264, PixolotlKitCheck 75, PomeCheck 27, SaveBookCheck 116, AudioCheck
  1272, FeedbackCheck 248, VfxCheck 1879, SoulCheck 72, LavaTrapCheck 71, LiquidCheck 42, LiquidLabCheck 52,
  ColliderStudioCheck 27, ForegroundCheck 532, KhMapsCheck 3391, MapContentCheck 5117 (565 tile kinds),
  ObjectEditorCheck 111, ObstacleCheck 332, FlowCheck 100, RealmCheck 44, RecruitShelterCheck 420, RunWalkCheck
  2076 (7 worlds), Zone6Check 115, TestingCheck 90. Thirty-nine mutants for this revision, all killed, each by a
  line that names its own promise; ForegroundCheck's walk ran green eight times in a row (it had one flaky
  assertion on the way, about which way a crab patrols: gone).
- **Open, the owner's to say:** the looks.
- **Not built:** a crest or a root for any face but the hill's pile (a stone wall whose top slopes would show a
  bare cut); a beach whose sea lies to its west; the editor's own guard against turning a thing with a top. The
  Bell Terraces keep their terraces: they are that map's design. `SlopeStance` lowers a body's own sprites; the
  zone-6 bosses that are not `CharacterController`s, and anything a kit draws at the body's point by code, are
  not lowered.
- **Seen, not touched** (both older than this work, both in v0.21.1's section below): the sky plate's stretched
  margin at the beach's far east; still water is not drawn under a whole-map look (the VOID).

## 0. Start here — v0.21.1 (2026-12-12, the `dynamic-water` session: where parts meet)

- **Where:** the same branch, `claude/dynamic-water-surface-360297` (worktree
  `.claude/worktrees/dynamic-water-surface-360297`), six commits on `main` at v0.19.2. **Merged and pushed at
  v0.21.2 on the owner's "Merge and push".** `Migration.md` §0 has the entry.
- **What it is:** the owner's three points on v0.21.0, built. (1) Windmill Hill is the concept's pile of boulders:
  its tiers and the six metres under its walking line. (2) No vertical corners: a terrace's open end gets an end
  piece (a heap of boulders on grass ground, a buttress on a terrace wall), every tier's foot a strip of plants,
  each band of tiers its own stretch of the strip. The collision is still block by block; an end piece is scenery
  behind the fighters. (3) Sunset Beach goes down into its sea (the dip from x 62, the shore at x 65, the sea bed
  from x 69) and its sea is OPEN: the foreground's wave sweeps up the sand to the shore, the strand's own sea lies
  over the sunken sand in front of the swimmers, and the pool keeps only its surface. Design: `RealmStyleBible.md`
  §2.9 ("Where parts meet"); engine: `MapCreation.gdd` §1.3; liquids: `Liquids.gdd` §8.4.
- **To see it:** Sunset Beach's east end, Windmill Hill, the Bell Terraces, the Royal Garden; or
  `MapScreenshot.tscn -- --out=/abs/dir --map=vk_sunset_beach --film=600 --every=6 --from=far --hero=67.6,26.9`.
  `ForegroundCheck.tscn -- --plans` prints what every map's ground shows.
- **Checks at this commit:** build 0 warnings, 0 errors; all 30 headless checks exit 0 on the committed tree
  (scratch HOME): BossFightCheck 618 (14 bosses), StatusCheck 98, BalanceCheck 253 (38 files), DictionaryCheck 2705
  PASS, CleopastarCheck 68, HudCheck 124, MainPageCheck clean, PixolotlAnimCheck 264, PixolotlKitCheck 75, PomeCheck
  27, SaveBookCheck 116, AudioCheck 1272, FeedbackCheck 248, VfxCheck 1879, SoulCheck 72, LavaTrapCheck 71,
  LiquidCheck 42, LiquidLabCheck 52, ColliderStudioCheck 27, ForegroundCheck 474, KhMapsCheck 3391, MapContentCheck
  5115 (565 tile kinds), ObjectEditorCheck 111, ObstacleCheck 332, FlowCheck 100, RealmCheck 44, RecruitShelterCheck
  420, RunWalkCheck 2076 (7 worlds), Zone6Check 115, TestingCheck 90. Twenty-six mutants for this revision, all
  killed.
- **Open, the owner's to say:** the looks. (The question this work turned up — Windmill Hill's blueprint asked for
  1:2 slopes and was built as two 3 m steps — was answered "Yes, real slopes" and built as v0.21.2, above.)
- **Not built:** a beach whose sea lies to its west (it would stay a cut).
- **Seen, not touched:** the Vanilla Kingdom's sky plate has a stretched margin that shows as faint streaks at the
  far east of the beach (it did before this work; the Kingdom of Horror's kit reflects its margins instead,
  `Tools/realm_art/kh_kit.py`). And under a whole-map look (zone 6's VOID) a map's still water is not drawn: the
  shared surface's passes hold no picture, so `Restyle` leaves nothing of them (true of every pool since v0.20;
  the beach's sea is then bare sand under the swimmers — `MapScreenshot -- --drain` shows it). A VOID look for
  liquids is its own small piece of work.

## 0. Start here — v0.21.0 (2026-12-12, the `dynamic-water` session: the foreground)

- **Where:** the same branch as v0.20, `claude/dynamic-water-surface-360297` (worktree
  `.claude/worktrees/dynamic-water-surface-360297`), now four commits on `main` at v0.19.2. **Merged and pushed
  at v0.21.2 on the owner's "Merge and push".** `Migration.md` §0 has the entry.
- **What it is:** under every Vanilla Kingdom map's walking line the ground shows its FACE, drawn by the game on
  solid ground only (the strand with its wave, the quay over one sheet of water with its basin, the city's bridge,
  terrace walls in tiers, the meadow), with figures before it. Design: `Docs/Art/RealmStyleBible.md` §2.9; engine:
  `Docs/MapCreation.gdd` §1.3; art method: `Docs/Art/RealmRepaintPipeline.md` §10.8; the owner's words are quoted in
  all three.
- **To see it:** any Vanilla Kingdom map; or `MapScreenshot.tscn -- --out=/abs/dir --map=vk_sunset_beach --film=420
  --every=5` (the wave), with `--pan` for the camera's travel. All 30 headless checks are green at this commit
  (`ForegroundCheck` 389 is the new one).
- **The owner has** the before-and-after sheets of the ten maps and five films. **Open, theirs to say:** the looks;
  and what I chose without asking — the Bell Terraces rise from the meadow (not six more metres of wall), the Royal
  Garden's clipped border and urns and its dressed-stone terraces, the castle's corner leaves sunk under the walk's
  line, the walking line raised to the concepts' 6 m on the six maps that stood 2 m over their bottom edge, a wind
  sway on the meadow, four maps sharing one meadow strip (each opens on another stretch; a second strip is one more
  picture, $0.08).
- **Not done, on purpose:** other realms (each gets its foreground the same way: faces for its ground kinds, a sheet
  of figures per district); the map editor's canvas still draws the ground as tiles (a face is what play shows);
  the Royal Garden's backdrop shows its headland plate's cut edge when the camera is far west (it did before this
  work: the v0.14.6 caveat on a moved plate); v0.20's own leftovers below still stand.

## 0. Start here — v0.20.2 (2026-12-12, the `dynamic-water` session; the usage window ended mid-wrap-up)

- **Where:** branch `claude/dynamic-water-surface-360297` (worktree `.claude/worktrees/dynamic-water-surface-360297`),
  three commits on `main` at v0.19.2: v0.20.0 the generated sea, v0.20.1 the shared liquid surface and the Liquid Lab,
  v0.20.2 Toxic and the checks. **Merged and pushed at v0.21.2 on the owner's "Merge and push".** `Migration.md` §0 has the
  three entries; the design is `Docs/Liquids.gdd` (v0.20), the sea's method `Docs/Art/RealmRepaintPipeline.md` §10.7.
- **The owner's brief** is quoted in `Liquids.gdd` §1a; what was decided without asking is its §13 (Toxic's own effect,
  the Vanilla Kingdom's water volumes drawn as Water, the Kingdom of Horror's painted mire left alone, …).
- **To see it:** `Godot --path . res://Scenes/Liquids/LiquidLab.tscn` (the lab, in the real arena); any Vanilla Kingdom
  map for the sea. All 29 headless checks are green at this commit.
- **Left undone when the window ended:**
  1. `StatusCheck`'s mutation run (script: the subagent's `mutate.py`, see `Docs/_handoff/toxic-status.md` §5; mind
     the new caveat in `fableland-headless-checks` about restored files and incremental builds).
  2. The lab film's acid station shows an invincible fighter, which takes no Toxic: film it with a vulnerable one
     (`LiquidLab.cs`, `hero.Invincible`) to see the green tint and the bubbles' aura (never seen in a window).
  3. The owner has seen the sea's clip and stills; the lab's clips were sent last. Their word on the looks, on §13's
     decisions, and on merging is open.
  4. Follow-ups: the Kingdom of Horror's mire as `Swamp` (the owner's call), a lava and an acid splash cue (a pool
     plays the water's), flow streaks for currents, reflections on a pool.
- The sections below are the realm-bosses line, as written (v0.19.3 merged at v0.21.3).

## 0. Start here — v0.19.3 (2026-12-12)

- **v0.19.3, BOSS Pixolotl: the Forgotten's 4-1 is fought against its own hero** (the `realm-bosses` session, on the
  owner's "Do Pixolotl next, then Cleopastar"; record `Docs/_handoff/realm-bosses.md` §8; `FOES.gdd` §8.3c,
  `Pixolotl.gdd`). **Merged into `main` at v0.21.3 on the owner's "Merge" (2026-12-13).**
  - **Her notch is my choice by the rule, the owner's to change:** RANIBOBER every 10 s (the hero's 15), in
    `Data/Balance/Bosses/Pixolotl.json`. The rest is the rule: 450 HP, ×0.6, poise 0.4 / 0.25, PumpKing's ring,
    1.5 ×, 5.6 m/s.
  - **She keeps her distance:** she holds the player in her bubbles' reach, backs away when they close in, and traps
    them with RANIBOBER when they stand on her garland (or beside her); in their face on none of it, she winds herself
    away along it. She stands through her ultimate's cast.
  - **Kit changes:** her bubbles take their thrower's side (a player's Pixolotl never adopts the boss's); her arrival's
    damage takes her damage scale like her other hits (the boss's 15, the hero's bonuses). `BossMark` draws the red
    placeholder mark for every hero's boss.
  - **Checks:** BossFightCheck 686 (15 bosses), RunWalkCheck 2075 (one fewer, expected: §8), BalanceCheck 238,
    DictionaryCheck 2778, HudCheck 124, FlowCheck 100, PixolotlKitCheck 75, PixolotlAnimCheck 264, FeedbackCheck 248,
    all green. Pictures sent (`Docs/_handoff/realm-bosses/boss_pixolotl_*.png`).
  - **Next:** BOSS Cleopastar (Starland), the same way (v0.21.4); then Sifu Pangda.

## 0. Start here — v0.19.2 (2026-12-12)

- **v0.19.2, every boss at 0.8 of its pace** (the owner, 2026-12-12: "Let's do 0.8x slower, then merge and push", and
  "Every boss at 0.8×" when asked which; record `Docs/_handoff/realm-bosses.md` §7; `FOES.gdd` §8.2). **v0.19.0–v0.19.2
  merged into `main` and pushed on that word** (main, LocalTimeScale and origin at v0.19.2).
  - Every boss file's `gaitScale` is 0.8: BOSS Pomegraknight 8 m/s, BOSS PumpKing and zone 6's stand-ins 6.4 m/s, the
    Ferryman and Asura 8 m/s, Māra 2.4 m/s. Sizes are unchanged (1.5 × for a hero's body).
  - At 8 m/s she stood idle on the Royal Garden: on a one-way rail just above the player, in reach but too steep for
    her slash's cone. Her legs now chase in that case too (jump up or drop through); a caveat in `fableland-foes-bosses`.
  - The boss check's pace rule is now "one pace for every boss, each slower than its kit" (a hero's boss at 8 m/s is
    faster than Sifu Pangda's 6.5).
  - **Checks:** BossFightCheck 618, RunWalkCheck 2076, FlowCheck 100, HudCheck 124, BalanceCheck 233, DictionaryCheck
    2705, all green.

- **v0.19.1, bigger and slower bosses and the HUD from the owner's sketch** (the `realm-bosses` session; record
  `Docs/_handoff/realm-bosses.md` §5–§6; `FOES.gdd` §8.2, the new `Docs/HUD.gdd`). Committed on
  `claude/sad-goldstine-d02ccc` after v0.19.0; merged and pushed with v0.19.2.
  - **Bosses:** every boss in a hero's body is 1.5 × its size (3 m) and ran at 0.6 of its pace (0.8 for every boss since
    v0.19.2). New keys `sizeScale` and `gaitScale` in each boss
    file; `CharacterController.SetBodyScale` and `GaitScale` (swimming is not slowed). Her brain jumps when a snag
    stops her (`brain.stallSec`): at 3 m she caught on the Royal Garden gazebo's finial.
  - **HUD:** the boss bar at the top middle (the boss's face in the middle, changing at the protagonists' HP bands; HP
    grows out to both ends and shrinks to the middle; chip, shake, flinch and sparks on a blow; numbers in debug mode
    only); the player's HP as a ring round the portrait (`HpBlockBar` removed); the item circle always shown; hearts
    top left; every picture looked up in the realm's folder first (`UiSkin`, `Assets/Sprites/UI/Realms/<realm>/`).
  - **Checks:** HudCheck 124 (was 35), BossFightCheck 615 (was 547), RunWalkCheck 2076, FlowCheck 100, BalanceCheck
    233, DictionaryCheck 2705, KhMapsCheck 3391, all green. Pictures sent to the owner (`Docs/_handoff/realm-bosses/v0191_*`).
  - **The owner's open choice** (record §6): hide the hearts in a run (one heart there, since a fall ends the run)? The
    other, the Ferryman's and Asura's pace, was answered by v0.19.2.

- **v0.19.0, the first realm boss that is its world's own hero: BOSS Pomegraknight** (the `realm-bosses` session;
  record `Docs/_handoff/realm-bosses.md`; `FOES.gdd` §8.2, §8.3b). Committed on `claude/sad-goldstine-d02ccc`; merged
  and pushed with v0.19.2.
  - **The rule, the owner's "Yes, as proposed" (2026-12-11, TBD #2 closed):** every realm boss has three times its
    hero's HP, 0.6 of its damage, BOSS PumpKing's poise (0.4 / 0.25) and ring (+10/s, +5 a point), and one notch on
    its signature; the rest is the hero's. PumpKing already fits it. Her notch: Blush every 7 s (the hero's 10). She
    casts the hero's placeholder Pome Grenade; the owner's later ultimate replaces it for both.
  - **She is the Vanilla Kingdom's 4-1** (`BossTable.Pomegraknight`, so `HomeBossOf("VK")` and `ForWorld("VK")`
    return her), on the Royal Garden or the Castle Sea Wall. She rushes in where PumpKing holds a tower: legs stick /
    chase / face; hands grenade / tornado / blush / seeds / slash, with a 0.3 s tell before a cut. Her file is
    `Data/Balance/Bosses/Pomegraknight.json` (`basedOn` the hero's, a `brain` block for her thresholds); her
    dictionary entry is `Data/Dictionary/Bosses/Pomegraknight.json`. A VK run as Pomegraknight meets her mirror; a red
    mark over her head (placeholder art) tells them apart.
  - **Checks:** BossFightCheck OK (547 checks, 14 bosses; her probes are `BossFightCheck.Pomegraknight.cs`;
    mutants without her tell, her stick rule or her seeds' bound across are caught), RunWalkCheck OK (2076 checks),
    BalanceCheck OK (233), DictionaryCheck PASS (2705). Pictures of her fight were sent to the owner
    (`Docs/_handoff/realm-bosses/`; the tool is `Scenes/Dev/BossPomegraknightShots.tscn`).
  - **Follow-ups** (the record's §4): her GDD's +20 % speed under Blush is not in her kit (the owner's call);
    PumpKing's "black prison walk-out" probe flaked once in five runs.
  - **Folded in on the lead's request:** HANDOFF §0's merged-and-pushed line, the closed editor-saves item, and the
    Royal Garden's "Boss." paragraph rewritten from the shipped map (`VanillaKingdomMaps.gdd` B2).
  - **Next:** the other heroes one at a time, by the same rule (Sifu Pangda, Cleopastar, Pixolotl); each wants its
    notch named first. Worlds with no hero yet keep the stand-in.

## 0a. Before that — v0.18.4 (2026-12-11)

- **v0.18.4 (`c40e362`) is on `main`: merged and pushed on the owner's "Merge and push" (2026-12-11), so `main`,
  `LocalTimeScale` and `origin` are all at it.** It came of a project review the owner asked for ("What else
  should we do now? Review the project") and their "Yes, with the split":
  - **The KNOWLEDGE split (v0.18.2, `claude/eloquent-rosalind-ffad82`) is merged.** `KNOWLEDGE.md` is the conventions
    core (19 KB, read it whole); the caveats live in seventeen topic skills, `.claude/skills/fableland-*/`, listed at its
    end. A new caveat goes at the top of its topic's file. v0.18.3's six caveats moved into `fableland-maps` and
    `fableland-map-editor-objects`; `Tools/knowledge/check_split.py` is green.
  - **The owner's compact Vanilla Kingdom maps landed.** On 2026-12-01 they chose the compact copies of Harbour Quay,
    Market Day, Bell Terraces and the Royal Garden; that commit (`4081caa`) stayed on a side branch while main took
    another v0.15.1, so the run dealt both versions of each (14 VK maps for their 10). The compact builders now build
    the four maps under the original names, and the larger builds are retired (`VanillaKingdomMaps.gdd` §6). The
    lesson is a caveat in `fableland-dev-tooling`: list `git branch --no-merged main` before every landing.
  - **The roadmap is current again:** `Docs/Instructions/00-OVERVIEW.md` §2 (what is built, what comes next).
- **Next, from the review** (`00-OVERVIEW.md` §2): v0.19 realm bosses, each world's own hero as its boss. The owner
  started the session `realm-bosses` for it (2026-12-11); the owner's "Yes, as proposed" settled the rule and v0.19.0
  built the first (above). Then the other five worlds brought to the current standard, one at a time.
- **Done 2026-12-11: no editor save stands in for a shipped map any more.** On the owner's "Archive them", then
  "Archive them too", seven old saves moved to `user://maps_archive_2026-12-11/`, whose `README.txt` lists them. Two
  came from `user://maps_1m`: `vk_arcade_canal` and `vk_market_day_compact`, the shipped maps of 2026-12-03 without
  the cloud zones (the second was dealt beside the new Market Day). Five came from `user://maps`: copies of shipped
  Palace of LOOING, Deserted, Starland and Banboo Maze maps saved on 2026-11-15, which stood in for those maps in
  runs. None held anything the shipped maps lack, and no saved map now shares a shipped id. (An earlier four VK saves
  went to `user://maps_archive_vk_2026-12-01/`.)
- **Open, the owner's:**
  - Playing the Kingdom of Horror's five maps: the machines' numbers are first guesses.
  - Tidying: 54 worktrees (27 GB), 57 of 64 local branches already merged, about 30 idle sessions; stale branches:
    four `worktree-agent-*` drafts (2026-11-25/26), the dropped delete-save branch (`claude/eloquent-meitner-e0caf7`),
    and `claude/vanilla-kingdom-map-variants-8593bf` (landed now).
- **v0.18.3, the Kingdom of Horror's trap maps** (the `kh-traps` session; record `Docs/_handoff/kh-traps.md`;
  `KingdomOfHorrorMaps.gdd` §3c, `KingdomOfHorror.gdd` §5.8): five maps, each around one lava machine (the Witch's
  Cauldron, struck; the Pumpkin Furnace, its roots stepped on; the Hollow Yard's dragon, kept; the Lava Wheel, its
  clock; the boss map's two Lava Gargoyles, their clocks half a turn apart). The old KH maps are in `Maps/Retired/`.
  **Merged and pushed on the owner's "Merge and push" (2026-12-11): `main`, `LocalTimeScale` and origin at `cb99dee`.**

## 0b. Before that — v0.18.0 (2026-12-11)

- **Liquids are v0.18.0, finalized by the owner ("定稿", 2026-12-11), on the branch `claude/liquids-v018-e411cc`**
  (the `liquids` session, started by `kh-art` on the owner's word). **Read `Docs/Liquids.gdd`; the record is `Docs/_handoff/liquids.md`.**
  - A liquid is a numeric file: `Data/Balance/Liquids/Lava.json`.
  - **Moving**, it is gameplay particles that burn and carry in proportion to the particles on a body.
  - **At rest**, it is pools in the basins a map marks (`core.basin`). A pool is a soft volume a fighter wades in and
    burns in.
  - The two are joined by volume, and the pools drain while nothing pours.
  - It is drawn as the owner asked, after Where's My Water?: particles only, fuzzy edges, trails, near ones fused.
    On the owner's 先打磨 it was polished once (v0.17.31): the realm's painted lava colours, a hot heart, its own
    light, cooled plates instead of blotches, a thinner sheet.
  - On the Hollow Yard the dragon's pour fills the east channel (13.1 s), spills across the dais over the tree's roots
    into the west channel (20.4 s), and floods the lower floor to its cap (26.8 s).
  - `LiquidCheck` is new and green, and so are the other checks.

  **Open, the owner's:**
  - merging the branch into `main` and pushing. Nothing is pushed or merged;
  - my choices in `liquids.md` §2, kept as built: the drain at 1.5 m²/s, a spill climbing the tree's one-cell mound,
    lava drawn in front of the fighters, and 26.8 s to flood (3.3 m²/s would give the agreed "about 25 s").

  **Follow-ups** are in `liquids.md` §6; first among them, the sheet across the dais is still a little thick and shows
  vertical bands.

- **The Kingdom of Horror's art is being redone (2026-12-09, the `kh-art` session, branch `claude/kh-art-f1bd9c`).** The
  owner reviewed the dressed maps of v0.17.16: "现在的地图非常丑陋": the Vanilla Kingdom's method was not followed
  (concept, then each asset on its own, then maps from the assets), the backgrounds repeat castles and have no main
  subject. They asked for an art review, a concept bake-off across models, one haunted vine and one haunted tree with
  three growth stages each joined by Rika clips, then the maps. **Read `Docs/_handoff/kh-art.md` first**: the review
  (done, v0.17.18); the owner's choices (GPT Image 2.6; Rika run as a test; $4 in all; every map must have a main
  subject, which one is the session's call); the concepts painted with them and the vine's and the tree's three stages
  with Rika's growth between (v0.17.19, sent); both plants drawn from them in the game (v0.17.20, pictures sent); what is
  next (the objects one by one from the map concepts, the kit, the five maps recomposed: it waits for the owner's word
  on the look). The "sprites follow-up for `kh-vines`" below is replaced by that task and must not be sent; retiring the
  old maps waits for it too. **Where things are: v0.17.28 `53e7985` was pushed on 2026-12-10; `main`,
  `LocalTimeScale` (the main checkout) and origin are all at it** (corrected in v0.17.29: this paragraph and the one
  below said origin's `main` was still v0.17.17 and that the push waited).
- **The realm has an object kit and its first map is edited again (v0.17.22, `kh-art.md` §7).** The owner took the third
  round's look as good enough for assets ("这次还可以… 这不妨碍我们生成assets") with three complaints: less detail than the settled
  concept, odd sizes (the dragon "太扁了"), maps without challenge; and the order "我们需要重新设计很多assets，然后重新编辑地图". Done:
  seven sheets painted new by GPT Image 2.5 Sunburst from the first round's district concepts (the five subjects designed
  again, a swinging walkway, four traps; $0.51), and with the first round's free sheets cut into **105 object kinds with
  their own colliders** (`Assets/Objects/KingdomOfHorror/`, `Tools/realm_art/kh_objects.py`; in the editor's library). One
  map edited again from them, harder on both roads, as a draft outside the pool: H1,
  `Maps/Drafts/kh_hollow_yard_redo.json` (`Tools/realm_maps/build_kh_redo.py`). The vine and the tree are in the settled
  look too (v0.17.23: stage sheets painted again, the four Rika clips made again). The owner took the pilot's direction
  ("对，做其余四张") and **all five maps are drafts now** (v0.17.24: L1, S1, X1, B1 in `Maps/Drafts/`, pictures sent).
  On "可以，替换" **the drafts took the old maps' places (v0.17.25)**: `build_kh_redo.py` writes the pool's five maps,
  `KhMapsCheck` holds the new geometry and is green (3421), `build_kh_maps.py` no longer writes. v0.17.26 answers two points of the owner's on the
  Hollow Yard: its big gate vine is a haunted tree, and the dragon's wall is one painted building (`kh.dragon_viaduct`),
  not sections on stacked columns. **v0.17.27 builds the Hollow Yard to
  the owner's pen sketch** (`kh-art.md` §8): three background walls cut from the viaduct (a half at each edge), a
  clockwork dais, two cages, six points; **a vine or a tree that is still growing is a platform** (it strikes nobody
  and carries a fighter up; `KingdomOfHorror.gdd` §5.2); **the Lava Dragon is a mechanism** (`lavaDragon`, §5.7: its
  tail steps toward the pour, a blow turns it back). v0.17.27 was pushed on the branch on the owner's "ok push".
  **v0.17.28, on "add to dict, and merge":** the dragon is in the dictionary (`Data/Dictionary/Foes/LavaDragon.json`)
  and how it runs is a numeric file (`Data/Balance/Obstacles/LavaDragon.json`); the branch was merged into `main` and
  `LocalTimeScale` by fast-forward and **pushed on 2026-12-10: `main`, `LocalTimeScale` and origin at `53e7985`**.
  **The owner then opened the liquids talk** (two kinds: a flooding liquid that acts on contact, a static
  one that is a soft volume; the Hollow Yard as the example; then "we'll push the version to 0.18"): my proposal is
  in `kh-art.md` §9 with a picture, nothing of it is built.
  **Next, the owner's own task, their plan to come: liquids made again** (a pouring liquid fitted with particles, a
  flowing or still one drawn with live noise): the dragon's pour is a plain picture and a hazard until then, and the
  lava does not rise. **Open, the owner's:** three choices of mine on the dragon (`kh-art.md` §8a); retiring the first kit's unused `deco.*` tiles and dressing. API: $1.24 of $4.00; Rika 998.
- **The look the owner is judging now is the third round's (v0.17.21, `kh-art.md` §6).** The owner on the v0.17.19
  concepts: "两种艺术风格有点不搭边… 你在画新的概念图的时候有没有把之前的喂进去？" They had not been: the key concept was painted
  from the lock's words alone and came back flat and pastel, and everything painted from it followed. The six concepts
  are painted again (`KHE-…`) with the two settled pictures attached (`HC-C`, `KHC-KH-REALM-B`): same compositions and
  main subjects, the settled paint. Made in the ChatGPT app on the owner's subscription (their word: "open chatgpt
  instead of codex"; Chat mode, GPT-6.2, thinking effort Medium; `Docs/Art/OpenAIImages.md` §8), no dollars; sent with
  a before-and-after sheet. **Open:** the owner's word on this look; then the vine's and the tree's stage sheets and
  Rika clips painted again from it (they are still in the flat look: 32 Rika credits), then the objects and the maps.
  **The rule that came of it:** a realm's settled look goes to every picture as attached pictures, never as words
  alone (KNOWLEDGE v0.17.21).

*What follows is the state at v0.17.17 (2026-12-04), kept as written.*

*The owner's v0.17 brief (2026-12-04): "In this version, we need to fix the UI bugs, and make sure everything
works well" — the map editor's tools, the HUD's skill labels and cooldowns, buildings and plants that blocked
the way, the fountain — "After changing everything, turn to ver 0.17". Built in one chat as v0.16.11, closed as
v0.17.0. §0a is the v0.15–v0.16 line, §0b v0.14, §0c v0.13; §1 onward is older.*

- **Now building: the Kingdom of Horror** — the owner's second v0.17 brief (2026-12-04: "0.17 we focus on one thing: the
  horror castle where Pumpking live. The feature of this world: obstacles") and their sixteen answers the same day
  ("Let's do it I finished the answers").
  - **The design is `Docs/KingdomOfHorror.gdd`** (v0.17.5; §13 has every answer word for word). HollowCastle merges into
    the Kingdom of Horror (seven worlds; the swamp and the wood low, the lava and the castle high). The **soul** is a foe
    spawned like other foes: it flies through everything, its haunt deals damage, stuns 1 s and uses it up, it chases at
    9 m/s. The **haunted vine and tree** are obstacles, not foes: they grow at their own speed, block, strike on touch,
    grow back, and at higher levels grow and throw the Black Prison's pumpkins. Levels follow the Vanilla Kingdom's
    foes. **PumpKing's castle** starts from the map of 2026-12-03 (the owner confirmed it): the front tower becomes a
    gatehouse 15 m high with a vine in its gate and hoardings inside to jump back out.
  - **Readings of mine the owner has been told and may overrule** (GDD §13, last row): chasing is the soul's aggro from
    level 2, its explosions its skills at 4 and 6; vines evolve after 25 s; a haunt deals 15; the Kingdom's maps spawn
    crab 50, soul 50; two hoardings (5 m, 10 m) inside the gatehouse.
  - **Landed (2026-12-04), both built by Opus 5.5 sessions as plain shapes drawn by code:**
    - **v0.17.8, the obstacles** (`kh-vines`, branch `claude/kh-vines-fa33e3`): `Scripts/Obstacles/`, the Vine Zone, two
      library kinds with their settings behind ⚙, `Data/Balance/Obstacles/`, and PumpKing's castle with its 15 m
      gatehouse, the gate's vine, hoardings inside and a slow vine on the second terrace. `ObstacleCheck` (304).
    - **v0.17.9, the soul** (`kh-souls`, branch `claude/kh-souls-50f6c6`): `SoulFoe`, the spawner's third kind, the world
      mix in `Data/Balance/Shared/FoeMix.json` (the Kingdom: crab 50, soul 50). `SoulCheck` (72).
    - Their hand-offs (every decision and measurement) are `Docs/_handoff/kh-vines.md` and `kh-souls.md`; the GDD's
      as-built notes are §4.1 and §8.1. Both sessions are idle and kept (`local_434a99cc-…`, `local_ac1b19f9-…`).
  - **The map pool and how the art is applied: `Docs/KingdomOfHorrorMaps.gdd`** (v0.17.10; the owner: "Are we applying
    the art concepts to follow our design rule for maps?"). The Vanilla Kingdom's order: design, greybox and play, paint
    the kit from the concepts, dress, accept, retire the old maps. Five maps designed with coordinates (L1 The Drowned
    Path, S1 The Hanging Wood, H1 The Hollow Yard, X1 From Mire to Gate, B1 PumpKing's Castle), the rule of two roads
    (vines close the low one, souls haunt the high one), and the list of about thirty pictures to paint (§4.1). The
    three district concepts are treated as approved (the owner asked for them to be applied and changed nothing).
  - **The second round (2026-12-04 evening, on the owner's "Let's do it. Also apply the art assets to the map"). Landed,
    each from an Opus 5.5 session's branch, merged with no conflict:**
    - **v0.17.12, the worlds are one** (`kh-merge`, branch `claude/kh-merge-850228`): the pool of seven, HollowCastle
      retired (a save made on the pool of eight wakes and plays), the `hc` set as the castle district on high ground with
      its own theme. **The owner then typed into that session**: "Sure standardize the naming scheme and don't need to
      implement other realms yet. If we have credits try to fine grainedly generate other assets" — hence the naming
      scheme (`KingdomOfHorror.gdd` §2.1) and seventeen more piece sheets (`KingdomOfHorrorMaps.gdd` §4.3; $0.86).
    - **v0.17.13, the four greyboxes** (`kh-greybox`, branch `claude/kh-greybox-a8c61f`): `Maps/kh_*.json`,
      `Tools/realm_maps/build_kh_maps.py`, `KhMapsCheck` (every goal reached with one jump by all five, also under dealt
      vines). What moved from the design: `KingdomOfHorrorMaps.gdd` §3.1 (gates and trees are 9 m: a jump rises 8.27 m).
    - **v0.17.14, the kit** (`kh-kit` Part 1, branch `claude/kh-kit-922e9f`): `Tools/realm_art/kh_kit.py`, the sets `khc`,
      `khm`, `khw`, `khs`, three kit maps in `Maps/Dev/` that rebuild each concept, `Tools/realm_maps/kh_dress.py`.
  - **v0.17.16, the five maps wear the painted kit** (`kh-kit` Part 2, landed 2026-12-04 about 23:20 local): The Hollow
    Yard, The Drowned Path, The Hanging Wood, PumpKing's Castle and From Mire to Gate, dressed by their builders with no
    collider moved; the kit's three art changes and the seventeen fine-grained sheets are in; the Castle's kit lives in
    the castle district's set (`hc`), the rest in the Hollow's (`kh`), so `RunWalkCheck`'s red line of v0.17.14 is gone.
    What each map uses and what could not be dressed: `KingdomOfHorrorMaps.gdd` §4.5 and `Docs/_handoff/kh-kit.md`.
    Pictures: `Docs/_handoff/kh-kit/dressed/` (sent to the owner). **Still shapes drawn by code: the vines, the haunted
    trees, the pumpkins and the souls.**
  - **All 25 checks are green on v0.17.16** (2026-12-04, run one after another under a scratch HOME): build 0/0;
    MapContentCheck 5450 (548 tile kinds); KhMapsCheck 3178; RunWalkCheck 2142 (7 worlds); TestingCheck 90;
    BalanceCheck 193 (27 files); DictionaryCheck 49 entries, 2357 checks; CleopastarCheck 68; HudCheck 35; MainPageCheck
    clean; PixolotlAnimCheck 264; PixolotlKitCheck 75; PomeCheck 27; SaveBookCheck 116; AudioCheck 1236; FeedbackCheck
    248; VfxCheck 1851; ColliderStudioCheck 27; ObjectEditorCheck 111; FlowCheck 100; RealmCheck 44; RecruitShelterCheck
    419; Zone6Check 115; ObstacleCheck 304; SoulCheck 72; BossFightCheck 500. `PixolotlAnimCheck` is a timing check like
    `BossFightCheck`: under load from another session it failed once on v0.17.14 and passed alone.
  - **Not sent yet: the sprites follow-up for `kh-vines`** (the vine, the haunted tree and the pumpkin drawn from their
    painted sheets in place of the shapes code draws). Its text, word for word, is in the lead's hand-off file §8. Held
    for the usage window.
  - **Next:** send `kh-vines` the sprites follow-up (the text is in the lead's hand-off file §8); land it; then, on the
    owner's word, retire the six old maps (`horror_low_ground`, `horror_sea_level`, `horror_hanging_wood`,
    `dungeon_high_ground`, `dungeon_hollow_gaol`; PumpKing's Castle stays) and the two code-painted kits. Ask before every
    push: v0.17.10 to v0.17.16 are not pushed.
  - **For the owner to see or decide:** PumpKing's fight now plays the Hollow Castle's theme (most of its cells are the
    castle's); From Mire to Gate shows the Wood's far layer over the whole climb; the soul's pose sheet (refused by
    OpenAI's moderation) waits for their word; The Hollow Yard's lava fall burns whoever takes the low road across the
    east gap.
  - **Told to the owner, theirs to decide:** a random Fruit pumpkin lands within about 2.6 m of its vine at the Black
    Prison's 9–13 m/s (an aimed one flies as fast as its arc needs, up to about 36 m/s); from the tall tower BOSS
    PumpKing's heads now reach only the gatehouse's top, and the climb is reached from his low perch on the gatehouse.
  - **Open in the build:** no shipped map paints a Vine Zone yet (the five new maps will); Pixolotl's rewind does not
    wind an obstacle back; an obstacle does not ride a moving object; the obstacles' cues fall back to a foe's; the
    editor's ⚙ does not offer `soul` for a nest, and `MapContentCheck` does not check a soul weight.
  - **Art (the lead owns the look; the lock is GDD §10.1).** The owner picked **key B, witch green** ("b"); the anchor is
    `KHC-KH-REALM-B` and the three district concepts `KHC-KH-MIRE-A`, `KHC-KH-WOOD-A`, `KHC-KH-CASTLE-A`
    (`Tools/realm_art/kh_concept_prompts.json`), treated as approved since the owner asked for them to be applied.
    **The kit's pictures are painted (v0.17.11): twenty-five, twenty-four kept** — a shared sky, five in-place layer runs
    per district, and eight free sheets (castle pieces, grounds, liquids, platforms, scenery, the vine, the haunted tree,
    the pumpkin). Recipe `Tools/realm_art/kh_layers_prompts.json`; the list and what the pictures taught:
    `KingdomOfHorrorMaps.gdd` §4.2; seventeen more by `kh-merge` (§4.3). Tripo is at 0 credits; the API has **$2.88 left
    of the owner's $5**.
    **The soul's pose sheet is not painted:** OpenAI's moderation refused its wording, and a reworded retry was stopped by
    this app's permission check, so it waits for the owner's word; the soul keeps the shape code draws.
  - **Records:** the decisions page https://claude.ai/artifact/DrRvGnsdd3Wkr8Kzh2cuBk (ids `hc-*`, db `answers`); the
    brief, the measured boss map and the answers in `Docs/_handoff/lead/v017_horror_castle.md`.
- **Then the owner's answers to the v0.16 review page** (https://claude.ai/artifact/7gdC2ri7dyLX6gsZ3DVs1L, db
  `answers`: 16 of 17 saved; `v16-offering` has no answer, so the Offering stays), built on the v0.16 lead branch:
  - **v0.17.1, the design docs follow the game** in the seven places they disagreed: Pomegraknight walks 10 m/s; the
    homes are the game's (Cleopastar Starland, Pixolotl The Forgotten, Sifu Pangda Banboo Maze · Wulin: "Sifu in Wu
    Lin"), in their GDDs and every doc that called them provisional (TBD #19's realm half, #24, #37, #38 and #48
    closed); the Kashaya's extra 50 %; the mushroom's (f) rolls as (e); the gull's poop from level 1; Māra's Hand of
    the Wheel never in the Humans' or the Gods' realm.
  - **v0.17.2, the dictionary** (the `dictionary` session's branch `claude/v016-dictionary-6da165`):
    - one law for every file (v16-fields: "every file follow the same law"): a template per kind in
      `Data/Dictionary/_Templates/`; DictionaryCheck refuses a file off it; `Tools/dictionary/dictionary.py
      new|format|check`; `Dictionary.gdd` §2;
    - each entry's picture at the top of its page and its icon in the list (v16-look);
    - the invented lore of the enemies not designed yet is cut (v16-lore: "I haven't decide those enemies yet"; the
      items' summaries and PumpKing's lore kept, the lead's reading; every cut line is in `Docs/_handoff/dictionary.md`);
    - the boss crab under foes (v16-bosscrab: "You make the decision"), so 47 entries;
    - Wu Lin as the Banboo Maze's other name.
- **What changed, each from the owner's words** (records: `Migration.md` §0 0.16.11, `KNOWLEDGE.md` top two sections):
  - **The map editor** (`MapObjects.gdd` §10a). "The objects can also move. So we don't need a separate move tool":
    the rail is five icons; Objects takes V; with Marquee or Lasso a drag that starts on the tile selection moves it.
    "Hover time … reduce to 1 s": `HoverName.Delay` 1.0. "The previous tiles and library function are the same. Make
    them the same": one Library in every mode (`PalettePanel.cs` deleted) — a terrain tool turns it to ▦ Tiles, rule
    zones first; a tile kind's click gives it to the brush, a drag places it freely. "Put a same button to the library,
    so we can config the collision directly": ⚙ on every tile — an object kind's collider studio, a tile kind's effect
    area. "The collision configuration should be reflected to all the same blocks": tile copies placed as objects now
    read a repainted effect area at once (`InvalidateAdapters`, never called before). Found on the way: the Eraser and
    the Eyedropper knew only tiles; they act on objects now.
  - **Rule zones** ("designed to generate different clouds … important parts of the map to interact, for those who can
    climb to the high place"): they were dealt only by the editor's buttons, never in a fight. `RuleResolver.ForPlay`
    deals them in the arena (the node's own stream) and the Playtest; the Cloud Zone deals the VK cloud objects
    (temporary one-ways); zones over the high places of all fourteen VK maps and in the Cloud Court's corners
    (`rule.pl_cloudZone`). 2–10 clouds a fight, different each node (`MapCreation.gdd` §6).
  - **The HUD** ("we cannot see the skill label, and the CD number is also gone"): the E icon's letter was SVG text,
    which Godot never draws; the slots showed generic icons. Now each protagonist's own labels on Shift and E, on a light
    badge under the key, the cooldown's seconds large and outlined (`Hud.cs`, `SkillLabels.cs`).
  - **The skill labels** ("only black and grey, or transparent … make sure all the labels are readable. Also update the
    dict"): ten pictograms drawn as code (`Tools/skill_labels/make_labels.py`), five inks; the dictionary's skill 1 and 2
    name them (`Dictionary.gdd` §3), the viewer shows them, DictionaryCheck and the new HudCheck hold the rule.
  - **Only walls block** ("architects that have rooftop … plants and trees, shouldn't block the way. Only walls should
    block the way"): `objectkit.py walls-only` on 26 VK kinds; only `wall`/`rock` solids on kinds that are neither
    buildings nor plants stay (low stone walls, shore rocks, the breakwater).
  - **The fountain** ("its water should work the same as the merchant's roof"): both fountains' basins are 12 m
    springboards; a springboard that names its collider bounces from it only (the stall's counter no longer throws).
- **Decisions I took where the brief left room — the owner may want to look:**
  - "Only walls" reaches props too: crates, barrels, sacks, bollards, crab pots, sandcastles and the upturned boat
    are walked through now (they were "what you must jump over", 2026-12-01). The castle gatehouse counts as a
    building (it has a rooftop), so the castle map is no longer a wall map; hedges count as plants.
  - The garden fountain bounces too, at the same 12 m.
  - The labels are vector pictograms made by a script (no image-model spend); a realm's version can recolour the five
    inks or be painted from them.
  - Tile kinds in the library: a click paints (the old palette's way), a drag still places one freely as an object.
  - The zones' places (in `build_vk_maps.cloud_zones` calls): open sky within a jump of each map's high places.
- **Where:** the lead branch `claude/v0-15-protagonist-perf-737039` (worktree of the same name) = v0.17.10. **`main`,
  `LocalTimeScale` and origin are at v0.17.9 `89707e6`**, pushed 2026-12-04 on the owner's "Push" (a plain
  `git merge --ff-only` in the main checkout, then `git fetch . LocalTimeScale:main` and `git push origin main
  LocalTimeScale`; the line touched neither `project.godot` nor the owner's untracked art). v0.17.10 is one document and
  is not pushed. Push only on the owner's word.
- **How to see it:** open this worktree as the Godot project (`Godot --headless --path . --import` first in a fresh
  checkout); F5 for the arena's HUD; the title page's editor for the library. `MapScreenshot.tscn -- --out=<dir>
  --map=vk_market_day --deal=A,B` pictures a map's dealt clouds; `HudCheck.tscn -- --shots=<dir>` the skill slots.
- **Still open from v0.16** (§0a): Pomegraknight's ultimate; PumpKing's head radius as `shots.head.radiusM`; whether
  the owner wants the items' invented summaries and PumpKing's lore cut too (v16-lore was read as the enemies only).
- **Open from v0.17:** the owner's eye on the labels and the HUD badge; labels for the basic attack, ultimate and
  arrival (still `[]`); rule zones for the realms with no cloud art; `AGENTS.md` lags `CLAUDE.md`'s verify list. Asked 2026-12-04: whether
  Testing (DBG → TEST, debug builds only; built v0.13.4) stays under DBG or gets an icon of its own.
- **Checks at v0.17.9** (scratch HOME, headless, one at a time; all 24 green): build 0 warnings, 0 errors; the law
  holds (`dictionary.py check`); SoulCheck 72; ObstacleCheck 304; BalanceCheck 193 (27 files); DictionaryCheck 50
  entries, 2391 checks, 0 errors, 0 warnings; HudCheck 35; MainPageCheck clean; BossFightCheck 492; CleopastarCheck 68;
  PixolotlAnimCheck 264; PixolotlKitCheck 75; PomeCheck 27; SaveBookCheck 116; AudioCheck 1236; FeedbackCheck 248;
  VfxCheck 1851; ColliderStudioCheck 27; MapContentCheck 4109; ObjectEditorCheck 111; FlowCheck 100; RealmCheck 44;
  RecruitShelterCheck 418; RunWalkCheck 2163; Zone6Check 115; TestingCheck 90.
- **Usage:** v0.17.0 was one Opus chat with no sessions; v0.17.1–2 the v0.16 lead chat and its `dictionary` session;
  v0.17.3–9 the same lead chat (Fable) with two Opus sessions. On 2026-12-04 at about 17:20 local the 5-hour window
  stood at 73 % with the weekly reset a few hours away, so the third session was held.

## 0a. The v0.15 and v0.16 line as it landed (2026-12-02 → 12-03; it opened as "Start here — v0.16.10")

*v0.15 is the owner's protagonist pass. Their brief (2026-12-02) ran as five parallel sessions ("You
are in charge of everything … After that, let's discuss what decision you made"); the owner then
answered every decision on the review page, and round 2 built their answers (v0.15.10–12).
v0.15.12 is pushed; what came after is landed on the integrator branch and not pushed. Kept as written when v0.16.10 was
the start (it was pushed the same day); §0 above is v0.17. §0b is the v0.14 line, §0c v0.13; §1 onward is older.*

- **Now (2026-12-03): v0.16 is built and waits for the owner's review.** The owner's brief: "complete the 'dictionary' of
  everything … a numeric file for each identity (protagonist, boss, foes) … Suppose you are a senior game designer and
  handle the data structure." The design is `Docs/Tech/T60-DATA-FILES.md`.
  - **Numeric files:** 23 files in `Data/Balance/`, every protagonist, boss and foe, read strictly through typed
    `…Numbers` classes. Kits read `N` through `NumbersPath`, and a boss is its protagonist's file patched (`basedOn`).
    The `BalanceCheck` lint leaves 76 consts and 9 exports in code, all presentation or engineering.
  - **The dictionary:** 46 entries in `Data/Dictionary/`, a placeholder reader on the title's icon, and `DictionaryCheck`
    (0 errors, 0 warnings).
  - **Landed:** round 3 as v0.15.14–16; v0.16.0–9 in pieces (data-core, the four kits, the bosses, the dictionary).
    Every check is green on v0.16.9.
  - **The owner's review page:** https://claude.ai/artifact/7gdC2ri7dyLX6gsZ3DVs1L. It holds the data structure, the
    whole dictionary to browse, and 17 decisions with ids `v16-*` in its `answers` collection; read it with ArtifactData
    before interpreting a reply. Source: `Docs/_handoff/lead/v016_review_page.html`, plus the export from
    `DictionaryCheck -- --export`.
  - **Open:** the 17 decisions; pushing v0.15.13–v0.16.10; Pomegraknight's ultimate (the owner's to design); the skill
    labels' vocabulary and the dictionary's look; PumpKing's head collision circle as `shots.head.radiusM` (a hitbox,
    so balance). Item and realm numbers as files are later (T60 §9).
- **Where:** branch `claude/v0-15-protagonist-perf-737039` (worktree of the same name) = v0.16.10.
  `main`, `LocalTimeScale` and origin are at v0.15.12 `9c67f2b` (pushed 2026-12-03 on the owner's "Land and
  push now"); push again only on their word. The main checkout `/Users/cyclops/fableland`
  (on `LocalTimeScale`) holds the owner's uncommitted `project.godot` and untracked art, including
  the Rika take `Pome_tornado/rika_b6cdf7d3.png` (v0.15 copied it to
  `Pome_tornado/_rika/tornado_owner.png`): never touch them. v0.15.2–12 touch neither, so a plain
  `git merge --ff-only` there keeps them, and `main` (checked out nowhere) moves with
  `git fetch . LocalTimeScale:main`.
- **The owner's review page:** https://claude.ai/artifact/UQepfySUxZR8bAgtaHF7De — round 2 on top
  (what their answers became, the new pictures, ~26 new decisions with ids `r2-*`), round 1 below
  with their answers. Answers live in the page's database (collection `answers`, one document per
  decision id: `{choice, note, at}`); read it with ArtifactData before interpreting a short reply.
  Source: `Docs/_handoff/lead/v015_review_page.html` (`img/<kit>/…` → `Docs/_handoff/<session>/`,
  `img/r2/<kit>/…` → `Docs/_handoff/<session>/r2/`).
- **Round 2 (the owner's answers, ledger `Docs/_handoff/lead/v015_round2.md`):**
  - **PumpKing** (v0.15.10): soul 10.5 m/s; Shift bursts only the head on his neck; the head-on-body
    plan built (`PumpKing.Neck.cs`, no redraw); the BOSS throws three heads, Shift 8 s, "soul home";
    his castle rebuilt (45° climb, towers 6 m and 28 m).
  - **Cleopastar** (v0.15.11): Heliacal Rising on Tab (2 m throw + five stars); Nut's Decree shoots
    the sun; caught stars graze (10); the laser both ways; the Duat's inside is the tesseract of the
    owner's Interstellar stills (not in git; copies in `.claude/reference/duat-interior/` of this and
    the cleo worktree).
  - **Pixolotl** (v0.15.12, Fable): Shift takes her side only (`PixolotlDef.ShiftScope`); the owner's
    ultimate replaces Tiempo Muerto (`PixolotlTimeBubble.cs`; name proposed Camino de Cempasúchil);
    her arrival soaks 75 % → 0 over 3 s and bursts on crowd control. HP became a gated property in
    `CharacterController` and `BaseFoe` (`HeldHp`).
  - **Pomegraknight:** every decision kept; Pome Grenade is a placeholder until the owner designs
    her ultimate.
- **Round 1 (v0.15.2–9)**, records in `Docs/_handoff/{pomo,pumpking,pixo,pixo-rewind,cleo}.md`, history
  in `Migration.md` §0: Pomegraknight's moving Fire Tornado, higher seeds, fire patches, Pomegranate
  Drop; PumpKing's contact head, Soul Form, Make Way for the King; Pixolotl 7 m/s, small bubbles
  through platforms, her float; the tape (Shift); Cleopastar 7 m/s, the Eye of Ra, the Duat Gate;
  VFX and sound rows for every cue of the four kits; two read-only reviews' fixes (v0.15.8–9).
- **Open, for the owner:** landing and pushing; the `r2-*` decisions; Pomegraknight's ultimate;
  a playtest of PumpKing's castle (the front tower's 6 m jump, the 8 s Shift, three heads);
  Pixolotl's ultimate with a realm open is untested, a held boss's brain may fire one tap as it is let
  go, a bubble that catches nothing forms silently, a Tab mid-cast forfeits her heal; PumpKing's
  explode clip's teal halo; nobody has heard the new sounds; Sifu Pangda's rework (his sounds will
  need party-only sound loading, `Audio.gdd` §14).
- **Still open from v0.14** (§0a): choose between each of S2, L2, H2, B2 and its compact copy
  (`Docs/VanillaKingdomMaps/maps/variants/`; *chosen 2026-12-01: the compact copies, landed in v0.18.4*); Q1–Q5 unanswered (https://claude.ai/artifact/AxRkTb9JPkbEXPgmCt9Wjz);
  ground dressing (proposed, not started); smaller: H1's slopes are steps, the run check does not
  walk claim points, the Orchard backdrop's second sun, Testing's last setup picked an archived map,
  small props read small, the washing lines' posts. From v0.13 (§0b): the title page's placeholders,
  the save book's notes, Testing's "no extra foes" switch, the audio check's leak at exit.
- **v0.15.1, pictures without Tripo:** GPT Image 2.5 through OpenAI's API
  (`Tools/openai_image/openai_image.py`, manual `Docs/Art/OpenAIImages.md`), the key in
  `.secrets/openai_api_key`, about $0.05 a picture at high; `plan` before every `run`. No v0.15
  session spent on it.
- **Sessions:** five, all idle, each kept until the owner says it can go: `pomo`
  (`claude/v015-pomo-733a20`), `pumpking` (`claude/v015-pumpking-9cad91`), `pixo`
  (`claude/v015-pixo-0a1deb`), `cleo` (`claude/v015-cleo-121153`), `pixo-rewind`
  (`claude/v015-pixo-rewind-f62841`, Fable). Their worktrees are `.claude/worktrees/v015-*`. A
  session's next turn starts with `git merge --ff-only claude/v0-15-protagonist-perf-737039`. The app
  reuses old worktree folders: read `git worktree list`.
- **How work lands:** a session commits unversioned on its own branch with its text in
  `Docs/_handoff/<name>.md`; the integrator merges `--no-ff` in a commit carrying the version trio,
  `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`, checks the merged tree under a scratch `HOME` (a new
  worktree, and any merge that brings art, needs `Godot --headless --path . --import` first), and
  pushes `main` and `LocalTimeScale` on the owner's word. A new `*.Rewind.cs` says its `RewindSide`.
- **Checks at v0.15.12** (scratch HOME, headless): build 0 warnings, 0 errors; BossFightCheck 473 (13 bosses, the tape probe); PixolotlKitCheck 68;
  PixolotlAnimCheck 264 (three runs after the pump probe's fix); CleopastarCheck 68; PomeCheck 27; RealmCheck 44;
  Zone6Check 115; FeedbackCheck 246; VfxCheck 1739; AudioCheck 1206 (8.57 of 9.00 MB); TestingCheck 90;
  FlowCheck 100; RunWalkCheck 2163; MapContentCheck 3419.
- **Usage:** Pro plan. Round 1 ran four Opus sessions, one Fable session and two Fable review
  agents; round 2 three sessions (two Opus, one Fable).

## 0b. The v0.14 line as it landed — the editor rework, the VK art and the ten maps (2026-11-30 → 12-01)

*Kept as written while v0.14 ran (it opened as "Start here — v0.14.0"); §0 above is the state at v0.15.0.*

*The owner closed v0.13 on 2026-11-30: "we can jump to v 0.14 now. Main page and save page all
done. Then we'll start a new chat". This section is the state of the game at v0.14.0; §0a is the
v0.13 line as it landed, kept for its details; §1 onward is older.*

- **v0.14's goal (the owner, 2026-11-30):** rework the map editor and give the Vanilla Kingdom a
  pool of ten designed maps that replaces every VK map shipped today. **v0.14.1** wrote the design:
  `Docs/VanillaKingdomMaps.gdd` (four tiers — shore, lower town, upper city, castle — ten maps, each
  with its "language"; the object catalogue; open questions Q1–Q5) with every coordinate in
  `Docs/VanillaKingdomMaps/blueprints.json` (sketches: `Tools/realm_maps/blueprint_sketch.py --png`
  → `Docs/VanillaKingdomMaps/sketches/`), and the editor rework `Docs/MapObjects.gdd` (format 4: free
  objects whose kinds carry their own drawn colliders, motion, behaviours, map events; five build
  phases). This chat's branch `claude/vanilla-kingdom-map-variants-8593bf` is v0.14's integrator; the
  engine and the art run as sessions cut from it, committing unversioned with hand-offs in
  `Docs/_handoff/`. The owner's original beach was the Unity `MainArena.unity`
  (`/Users/cyclops/GloryOfFableland`): its layout is S1's source.
- **v0.14.2 (2026-11-30, the owner's "Yes, land it"):** the `map-objects` session's phase 1
  (`a0e570d`, map format 4 and the greybox kit; record `Docs/_handoff/map-objects.md`) merged, and
  the ten VK greyboxes built from the blueprints (`Tools/realm_maps/build_vk_greyboxes.py` →
  `Maps/Dev/vk_*_greybox.json`, dev maps never dealt to runs; pictures in
  `Docs/VanillaKingdomMaps/greybox/`). Sessions still out: `map-objects` (phase 2, the editor's
  Objects mode, on `claude/map-objects-engine-5cb372` — merge only its later commits next time) and
  `vk-art-kit` (Tripo art, `Docs/_handoff/vk-art-kit.md` when it reports). The owner's answers to
  the design questions arrive on the review page https://claude.ai/artifact/AxRkTb9JPkbEXPgmCt9Wjz
  (database collection `feedback`).
  Checks on the merged tree (scratch `HOME`): build 0 warnings, 0 errors; content OK (2490 checks,
  the ten greyboxes among them); run OK (2134); boss OK (298); testing OK (90). Pushed on the
  owner's "Yes, push" (main, LocalTimeScale, origin).
- **v0.14.3 (2026-11-30, the owner's "yes"):** both sessions' work landed in one merge — the engine's
  phases 2–5 (`MapObjects.gdd` complete: the editor's Objects mode, the collider studio, motion,
  behaviours, screens and sky cover, the tsunami event, nest foes) and the art kit (81 VK objects
  with measured sidecars, four backdrop sets, `ground.vk_sand`; records in `Docs/_handoff/`). Both
  sessions are idle with their briefs done. Not made: a terrace ground (H2) and a grass ground
  (H1, L3) — Tripo is down to 80 credits; the owner was asked about more. The art differs from the
  design's numbers in places (`vk-art-kit.md` lists them: the windmill's balcony is 4.6 m under
  the hub, the colonnade is one storey, the lighthouse gallery is at 14.8 m …); the map builder
  fits the maps to the art. Next: rig every art kind (`objectkit from-art`) and build the ten maps
  with art, then retire the old VK maps (`VanillaKingdomMaps.gdd` §6).
  Checks on the merged tree (scratch `HOME`): build 0 warnings, 0 errors; content OK (2716, 340
  tile kinds); run OK (2134); boss OK (298); testing OK (90); editor OK (25); studio OK (19).
- **v0.14.4 (2026-11-30):** every VK art piece rigged as a kind from its sidecar (85 VK kinds;
  ids are file names, variants share a `family`), six kit showcase maps in `Maps/Dev/vk_kit_*.json`
  with in-engine pictures (`Docs/Art/Realms/VanillaKingdom/ingame/`). Content OK (2930), editor 25,
  studio 19. The owner then asked for a session to classify the objects in the editor's palette
  (`object-library`, cut from this commit).
- **v0.14.5 (2026-12-01, the owner's "Yes, and clean the current map editor. VK needs a tag."):**
  the object library (classified palette, paint-program editor, buildings pass through) and the VK
  motion work (boats, crane, bell, flame, jet; per-copy clocks) landed; the realm reads "Vanilla
  Kingdom" in the map browser. Checks: build 0/0; content 3192; run 2134; boss 298; testing 90;
  editor 87; studio 27. **Sessions out:** `vk-maps` (builds the ten maps with art and retires the old
  eleven, branch `claude/vk-maps-…`, cut from `f2b9a44`, told to merge v0.14.5) and `object-library`
  (asked to clean the editor: fold each layer's settings, move the terrain tile palette out of the
  bottom dock, drop leftovers). Weekly usage at 89 % on 2026-12-01 (resets 2026-12-04 22:00).
- **v0.14.6 (2026-12-01, "you may edit the map, the editor cleanup and land them all"):** the ten VK
  maps with art are the realm's whole pool (the eleven old ones and the greyboxes retired) and the
  editor is tidied (record: `Docs/_handoff/vk-maps.md`, `object-library.md`). Checks: build 0/0;
  content 3178; run 2128; boss 298; testing 90; editor 90; studio 27. **The owner's other asks that
  day:** map variants — "For map you may copy and edit. Keep all the variants then I'll choose" (sent
  to `vk-maps`: compact copies of S2, L2, H2, B2 and a shorter H2 tower, all kept); the ground — "what
  do you think best suit the game? … concatenate and have edge performance" (proposed: grassy earth
  and terrace stone as layered strip atlases like sand / quay / walk, one Tripo image each from the
  80 credits left; waiting for the owner's yes); old saves — run saves keep only the seed (safe), but
  four of the owner's own saved maps are old VK maps a run can still deal (`user://maps_1m/
  castle_sea_wall_vk.json`, `user://maps/vk_seashore_1/2/3…`): asked whether to move them to an
  archive folder. Not pushed since v0.14.2.
- **v0.14.7 (2026-12-01):** the four compact variants (S2, L2, H2, B2 `*_compact`) landed beside the
  maps as built, with a 75 % lighthouse and a 60 % bell tower; the owner chooses between each pair
  (pictures: `Docs/VanillaKingdomMaps/maps/variants/`). Checks: content 3405, run 2163, boss 298,
  testing 90, editor 90.
- **v0.14.7 pushed** (2026-12-01, the owner's "push"). The owner's four old VK saved maps were moved
  to `user://maps_archive_vk_2026-12-01/` ("archive the old"; README there). **v0.14.8:** the grass and
  terrace grounds landed and are in H1, L3, B2, H2 and the compact copies (record:
  `Docs/_handoff/vk-art-kit.md`); pushed on "Land and push". Open: H1's slopes as slope blocks; a richer
  ground body if wanted (240 Tripo credits).
- **Where:** `main` = `LocalTimeScale` = origin = v0.14.0 once pushed (v0.13.7 `ea81273` before
  it). The main checkout `/Users/cyclops/fableland` (on `LocalTimeScale`) holds the owner's
  uncommitted `project.godot` and untracked art (`Assets/Arts/`, `Pomegraknight/Poster/`,
  `pome_idle/Pomo_initial.png`): never touch them. When no incoming commit touches them, a plain
  `git merge --ff-only` there keeps them; `main` is checked out nowhere (`git fetch . <branch>:main`
  moves it). The owner's Godot editor is often open on the main checkout. The art line
  `claude/art-pilot-phase-1-8db562` is still at v0.13.0: fast-forward it to `main` before landing
  anything there.
- **What v0.13 delivered** (details in §0a and `Migration.md` §0): v0.13.0 the Vanilla Kingdom's
  foes redrawn and animated; v0.13.1 the run map on the torn pages; v0.13.2 the VK harbour town and
  castle sea wall with live water (`WaterFx`) and the per-layer art method
  (`Docs/Art/RealmRepaintPipeline.md` §10); v0.13.3 the main page and save book concepts
  (`Docs/MainPage.gdd`); v0.13.4 Testing mode under DEBUG (DBG → TEST, `Docs/TestingMode.gdd`);
  v0.13.5 the title page in the game; v0.13.6 the save book and the look of Endless darkness
  (zone 5); v0.13.7 zone 6 with nothing to continue opens the save book.
- **Open, for the owner** (each in its hand-off under `Docs/_handoff/`):
  - *The title page* (`mainpage-build.md` §3): the spiral cursor and the six icons are
    placeholders drawn in code; the real cursor not yet seen on a Retina screen; a 4:3 window
    crops Sifu Pangda. Next there: the tornado spinning with its gold rim, the protagonists' own
    hover clips, keyboard and gamepad focus over the zones.
  - *The save book* (`savebook.md` §5): the page arrows on the pages' corners, a folio on each
    page, the lamp open to everyone for now, the seed tag writing under DEBUG, the Cloud Court
    sealed even under DEBUG, zone 6's variant once reached, "Began in …".
  - *Set aside by the owner:* Endless darkness's mode and its one save; the Cloud Court as a
    playable world; the delete-save branch `claude/eloquent-meitner-e0caf7` (never landed; the
    book has its slot delete).
  - *Testing* (`testing-mode.md`): "a no-extra-foes switch" is the first thing worth adding;
    `Docs/DEBUG_MODE.md` §1 and §9 say 13 items (there are 14); an ordinary goal at LV4 or LV6
    takes LV1's mission numbers.
  - *The VK maps* (`vk-kit.md`): the two demo pages lack the last art fixes; the walls sealing
    both maps' ends are plain stone columns; smaller limits listed there.
  - The audio check leaks 99 audio-stream objects at exit (older than v0.13).
- **Sessions:** none is working. Finished and landed, each kept until the owner says it can go
  (the app reuses old worktree folders for new branches, so a folder's name says nothing about its
  branch — read `git worktree list`): `mainpage-concept` (`claude/mainpage-concept-d266c2`),
  Testing (`claude/upbeat-mccarthy-4d93f9`), the title page (`claude/nervous-robinson-bcc8c3`), the
  save book (`claude/agitated-bell-645e4a`), `vk-kit` (`claude/vk-concept-to-game-c45803`), the
  set-aside delete-save session, and the older ones in §0a. The v0.13 integrator's branch was
  `claude/vk-map-import-v0132-292d95` (worktree `.claude/worktrees/tripo-cli-setup-login-59ba8b`).
- **How work lands:** a session commits unversioned on its own branch and hands its text over in
  `Docs/_handoff/<name>.md`; the integrator merges it `--no-ff` in a commit that carries the version
  trio, `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md` (and `CLAUDE.md` / `AGENTS.md` when asked),
  checks the merged tree under a scratch `HOME`, and pushes `main` and `LocalTimeScale` on the
  owner's word. Each push is asked for, except a batch the owner names ("merge and push them once
  finished" covered the sessions out on 2026-11-30, not the integrator's own follow-ups). A peer
  session's relay of the owner's word is checked against that session's transcript first.
- **Checks at v0.14.0** (scratch `HOME`, all passing on the v0.13.6–7 trees): build 0 warnings,
  0 errors; map content 1306; run 2134; boss 298; testing 90; title page clean; save book 116;
  audio 1108; flow 100; recruit + shelter 418; the others at their counts in §2.
- **Usage:** Fable's weekly limit is used up until 2026-12-04 22:00 local; sessions run on Opus 5.5
  (a session started from an Opus session inherits it).

## 0c. The v0.13 line as it landed — the art line, the owner's answers, each landing (2026-11-29/30)

*Written at v0.12.22 and brought up to date at each landing (now v0.13.7); §1 onward is as
v0.12.21 left it, except the pilot's bullet in §1, the table and the check counts in §2, the
answered questions in §4 and three lines in §5.*

- **v0.13.7 — zone 6 with nothing to continue opens the save book (2026-11-30; the owner's
  "Yes, the book").** With no save, or a last save that will not load, clicking the typhoon
  opens the save book (`MenuController.ContinueLastRun`): on its first page, where the quill
  starts a new game, or on that save's smudged page (`SaveBook.Open(host, slot)` opens on a
  slot's page). The old slot panel is now opened only if the run system is missing. The page
  check tests both cases; `Docs/MainPage.gdd` §6 and `40-QA.md` say so. Checks: build 0 warnings, 0 errors;
  `MainPageCheck` clean; `SaveBookCheck` OK (116); `RunWalkCheck` OK (2134, 8 worlds).
- **v0.13.6 — the save book and the look of Endless darkness (2026-11-30; the save book
  session's branch, landed on the owner's standing word: "Keep an eye on the sessions, and merge
  and push them once finished").** The owner: "Seems we don't need the delete-save branch anymore,
  if the new save method is implemented. Let's implement the save book and the visual for endless
  darkness for now." `claude/agitated-bell-645e4a` (`d52cc88`, two unversioned commits on v0.13.3)
  was merged with no conflict. Its record is `Docs/_handoff/savebook.md` (kept as it is).
  - **What landed.** `Scenes/SaveBook.tscn` + `Scripts/Menu/SaveBook/`, the book (SB-A) laid over
    the screen: three pages, one per slot, cycling (3 → 1); a written page shows its save in ink
    that bends into the gutter (the fighters as HP faces, battle team first, the held item in the
    circle under each, five at most; the day, wonder cores, stamina, "Began in …"; the run's five
    worlds, zone 6's variant once reached, the backpack, the tally, "A battle waits."); the SEED tag;
    a blank page for an empty slot, a smudged one for an unreadable save; a click plays a page. The
    quill: a new game on an empty page, "Want to overwrite? The erased campaign will be marked as
    defeated." on a written one; its place, Esc or a right click puts it back. A new game: the
    first in the Vanilla Kingdom, later ones through the thought bubble's six world pages; a world
    opens once its boss fell in an earlier game, DEBUG opens all but the Cloud Court (not in the
    pool yet); a game can begin in any open world (`RunSaveData.HomeWorld`, absent = VK). The lamp:
    the dark art and one blank Endless page, the look only. `GameProgress` (`progress.json`, beside
    the settings): games started, wins, defeats, bosses beaten. The slot delete came from the
    delete-save branch.
  - **The integrator's part.** Zone 5 opens the book (`MenuController.OnZonePressed`, the one
    line the hand-off gave); the page check now opens and closes the book there. **A Testing fight
    could have fed the record:** the sandbox puts its fight's node in the index, so a won test fight
    against a capital would have opened that world's page — `!IsSandbox` now guards
    `NoteBossDefeated`, and `TestingCheck` asserts the Kingdom of Horror's page stays shut after
    its boss win (a mutant with the guard taken out fails it). KNOWLEDGE v0.13.6.
  - **For the owner to confirm (its §5):** the page arrows on the pages' bottom corners (the sketch
    had them outside the book); a faint folio on each page; the lamp works for everyone for now
    (the GDD's gate, a win with no protagonist dying, waits for the mode); the seed tag also writes
    under DEBUG; the Cloud Court sealed even under DEBUG; zone 6's variant shown once reached;
    "Began in …" on the left page. **Open:** Endless darkness's mode and save are not built.
    (Zone 6's "nothing to continue" opened the old slot panel here; v0.13.7 opens the book.)
  - **Checks on the merged tree** (v0.13.4, v0.13.5 and this one, scratch `HOME`): import 0;
    `dotnet build` 0 warnings, 0 errors; `TestingCheck` OK (90); `MainPageCheck` clean;
    `SaveBookCheck` OK (116); `RunWalkCheck` OK (2134, 8 worlds); `AudioCheck` OK (1108);
    `FlowCheck` OK (100); `RecruitShelterCheck` OK (418). The guard's mutant: `TestingCheck` failed
    ("a test fight's win fed the record that outlives runs") with the guard taken out.
- **v0.13.5 — the title page, first playable (2026-11-30; the `build-the-new-main-page`
  session's branch, landed on the owner's standing word: "Keep an eye on the sessions, and merge
  and push them once finished").** `claude/nervous-robinson-bcc8c3` (`6e9bfa2`, started by
  `mainpage-concept` from its card) was merged with no conflict. Its record is
  `Docs/_handoff/mainpage-build.md` (kept as it is); what is built is `Docs/MainPage.gdd` §6.
  - **What landed.** The game opens on the continent (`Scenes/Menu.tscn`, still the main scene,
    rebuilt around `Scripts/Menu/MainPage.cs`; `MenuController` keeps its flows). Zones 1–5
    crossfade their realm into colour on hover (a soft mask per zone; the protagonist lifts and
    bobs); zone 6 brings up the VOID king's smile and a spiral cursor; zone 6 continues the save
    written last, zone 5 opens the saves (the save book from v0.13.6), zones 1–4 do nothing.
    Bottom left: Settings, Map Creation (debug builds), Credits, Trophy, Dictionary ("not built
    yet"); Quit bottom right. A protagonist's own picture counts as its realm wherever it reaches.
    New check `Scenes/Dev/MainPageCheck.tscn` (`40-QA.md`).
  - **For the owner to confirm (its §3):** zone 6 with no save opens the saves (or start a new
    game at once?); "the last run" is the slot file written last; a broken last save opens the
    saves with the reason, with no fallback to an older one; the VOID king blurred at 55 % at rest,
    sharp and smiling on hover; the spiral cursor and the six icons are placeholders drawn in code;
    the page covers the window (a 4:3 window cuts into Sifu Pangda's right edge). **Not seen yet:**
    the real spiral cursor on a real screen and its size on a Retina screen.
  - **Next there:** zone 6's tornado spinning with its gold rim, the protagonists' own hover clips,
    keyboard and gamepad focus over the zones, the owner's refined cursor. Seen in passing: the
    audio check leaks 99 audio-stream objects at exit (older than this build).
- **v0.13.4 — Testing mode, under DEBUG (2026-11-30; the `testing-mode` session's branch,
  landed on the owner's "Yes, land it").** The owner: "The testing mode is basically an DIY mode
  that you can build your team freely and challenge any level freely … useful if we want to test
  a particular fight, say a boss fight using a particular protagonist"; then "everything related
  to testing and debugging should be enabled under the debug mode". `claude/upbeat-mccarthy-4d93f9`
  (`6ca16a9`, 3 unversioned commits on v0.13.2) was merged with no conflict. Its record is
  `Docs/_handoff/testing-mode.md` (kept as it is); the design and what was built:
  `Docs/TestingMode.gdd` (v1), review page https://claude.ai/artifact/GK9T5SixPoAEsazRWatvfh.
  - **What landed.** DBG on → **TEST** under SKIP (`DebugManager`) opens
    `Scenes/Testing/TestingSetup.tscn` outside a run (on a run's map, shelter, event or fight it
    says "Save & Quit first"; in a test fight the button reads SETUP and goes back). The screen
    (`TestingSetupController`) sets the fight (place, world, node level, band, goal, boss, the
    map dealt / picked / legacy, the VOID drawing), the team (up to five, each with HP, bonuses,
    ult %, held item, mushroom, cooldowns) and what is around it (day, foe level, seed, node id,
    the backpack with enchants, realm law, zone 6's variant, gate or core, gravity, seals, Māra's
    powers); presets and **Last fight** (the default) live in `user://testing/`. The fight is the
    run's own: `RunState.BeginTestFight` builds a sandbox run through `BuildAdventure` (extracted
    from `BeginAdventure`, no change in behaviour), then writes the tester's choices over it.
    Every way out lands on the unchanged setup. The run's one save writer, its one deleter and
    its exits refuse a sandbox run. The arena's only change: `AdventureContext.FoeLevel` (0 = the
    rule). `MenuController` is not touched.
  - **The owner's answers** (the review page): Q1 by ruling (under DEBUG, no icon), Q2–Q6 "as
    recommended", "add a default setting is the last fight", "the team build can be increased at
    most 5".
  - **Open (noticed there, not changed):** `Docs/DEBUG_MODE.md` §1 and §9 still say "all 13
    catalog items" (`ItemCatalog` has 14); an ordinary goal at LV4 or LV6 takes LV1's mission
    numbers (`MissionTable`'s default arm; harmless in a run, noted on the screen); "a
    no-extra-foes switch" is the first thing worth adding beyond what a run can produce. The
    hand-off's line for `CLAUDE.md` and `AGENTS.md` ("Verify before committing": the testing
    check for Testing, the sandbox run or the run's save and exit doors) was added on the
    owner's "Yes, with the line".
  - **Checks on the merged tree** (scratch `HOME`, after merging onto v0.13.3): import 0;
    `dotnet build` 0 warnings, 0 errors; `TestingCheck` OK (89 checks); `RunWalkCheck` OK (2134
    checks, 8 worlds); `BossFightCheck` OK (298 checks, 13 bosses). On its branch the session
    also passed `FlowCheck` (100) and `RecruitShelterCheck` (418); v0.13.3 added no code.
- **v0.13.3 — the main page and the save book, as concepts (2026-11-30; the
  `mainpage-concept` session's branch, landed on the owner's word: "main page and save page
  session completed its mission. Now push that part").** No game code: the concept phase is
  closed, and the build is the detail sessions of `Docs/MainPage.gdd` §8.
  `claude/mainpage-concept-d266c2` (`4871792`, 12 unversioned commits on v0.13.1) was merged
  with no conflict. Its record is `Docs/_handoff/mainpage.md` (kept as it is).
  - **What landed.** `Docs/MainPage.gdd` (DRAFT: the owner's fourteen briefs verbatim and the
    decisions). The art under `Docs/Art/MainPage/` (previews; the originals are in
    `/Users/cyclops/fableland/ArtOriginals/MainPage/`): the chosen picture **MP-D2**, the
    continent from above cut apart by the void, the VOID king hidden in a black typhoon, as
    layers (`layers/`: the grey `bg_rest` and `bg_colour` for a hovered zone, five fighter
    cut-outs placed by `layout.json`, the VOID king at rest and smiling with blurred copies, the
    quill cursor, the six world pages of a new game); the save book **SB-A** with
    `SB-A-CLEAN` and `SB-A-DARK`; the owner's two sketches. The tools are in
    `Tools/mainpage/`; `Docs/IDEAS.md` §7 got two sparks. Review page:
    https://claude.ai/artifact/LbMsUjRDCReULdbQ7fXw4e.
  - **The owner's decisions (2026-11-29 and 30).** The page is a bird's-eye view of the whole
    continent, pale and cut apart by the void; the five protagonists float above their realms in
    full colour (Pixolotl over the Forgotten City, PumpKing the Dark Wood, Cleopastar Starland,
    Sifu Pangda the Banboo Maze, Pomegraknight the Vanilla Kingdom); the background and the
    fighters are separate pictures. Hovering a zone gives its realm its colour back and floats
    its protagonist. Clicking zones 1–4 does nothing. Zone 6, the centre (a blurred VOID king,
    not a fixed character), continues the last run; Pomegraknight (zone 5) opens the save book.
    Quit is at the bottom right. **There is no Testing icon:** testing and debugging live under
    DEBUG mode (the DBG button). The save book (SB-A) has three pages, one per save slot, and its
    arrows cycle; a page shows its save (the fighters with their HP faces and held items, the
    day, wonder cores, stamina, the worlds visited, zone 6's variant, the backpack, the tally); the
    SEED tag shows the run's seed, and seeds are typed; a finished run, won or lost, empties its
    page. The quill is a vertical cursor: on an empty page it starts a new game, on a written
    one it asks to overwrite ("The erased campaign will be marked as defeated"); clicking its
    place or Esc puts it back. The first new game starts in the Vanilla Kingdom; later ones open
    a thought bubble with six world pages on their cultures' papers, and a world is unlocked by
    beating its boss once in an earlier game (DEBUG unlocks all). The lamp is the Endless
    darkness switch, which is set aside, with one save of its own; so is the Cloud Court as a
    playable world (its colour, its page's silk purple, is settled).
  - **Open.** The build: the detail sessions of `MainPage.gdd` §8 (the continent in colour and
    drained, zone 6's VOID king and vortex, a hover clip per protagonist, the page scene that
    replaces `Scenes/Menu.tscn`'s look, the save book). The quill's overwrite needs a slot
    delete: the delete-save branch (§0, "Waiting to land") has one. Tripo: round 2 used 8 of its
    10 images (the counter read 1080).
  - **Checks:** no game code changed; on the merged tree import 0 and `dotnet build` 0 warnings,
    0 errors (for the version trio).
- **v0.13.2 — the Vanilla Kingdom's harbour town and castle sea wall, with live water
  (2026-11-29; the `vk-kit` session's branch, landed on the owner's word).** Version 0.13's
  goal, in the owner's words: "import the remade map for vanilla kingdom, and update the map's
  art". `claude/vk-concept-to-game-c45803` (`79433f2`, 22 unversioned commits on v0.12.26) was
  merged into a fresh branch cut from `main` (v0.13.1), with no conflict. Its record is
  `Docs/_handoff/vk-kit.md` (kept as it is); the method is `Docs/Art/RealmRepaintPipeline.md`
  §10.
  - **What landed.** Live water in the engine: `Scripts/MapCreation/Runtime/WaterFx.cs`, four
    `canvas_item` shaders (`sea`, `ripple`, `foam`, `mirror`) that a tile asks for by its
    kind's `waterFx` prop (`TileProps.WaterFx`, `RealmTiles.Backdrop(..., waterFx)`, applied in
    `MapVisualBuilder`); `MapContentCheck` runs `WaterFx.SelfTest`. Two VK maps:
    `Maps/harbour_town.json` (`harbour_town_vk`, every band, the four goals) and
    `Maps/castle_sea_wall.json` (`castle_sea_wall_vk`, a boss arena, hardship 4). Their tiles:
    `VanillaKingdomTownTileSet` and `VanillaKingdomCastleTileSet`, registered in
    `TileRegistry.cs`, with art under `Assets/Sprites/Tiles/VanillaKingdom/` (`Backdrop/Town`;
    `Backdrop/Castle` with 22 sea-thing variants; the grounds `ground_vkt_quay*` and
    `ground_vkc_walk*`; the castle's one-way platforms `platform_vkc_*`). The separation
    pipeline: `Tools/realm_art` (`vk_town.py`, `vk_castle.py`, `vk_variants.py`, `backdrop.py`,
    `parallax_demo.py`) and `Tools/realm_maps` (`backdrops.py`, `build_harbour_map.py`,
    `build_castle_wall.py`). Also from the branch: the realms' concept previews moved from
    `Docs/Art/StyleExploration/img/` to `Docs/Art/Realms/<Realm>/{concept,explored}/`; the
    old watercolour beach ground deleted (the owner's answer 7 below); `/ArtOriginals/` in
    `.gitignore` (the full-size originals' home in the main checkout).
  - **The owner's decisions (2026-11-29, in that session).** **One drawing per layer** ("each
    layer should have their own drawing": one Tripo run per standard layer, §10.2). **Variants
    for substitution:** what stands in the sea is drawn several times over ("let it draw more
    for substitution. Water house, lighthouse and kayak are the same"): 22 variants, each with
    its reflection (§10.6b). **The castle is kept as a second VK boss arena** beside the
    beach's ("Keep it"): a run may deal either. **The harbour is in the VK pool** for every
    band, so runs deal it from now on. Earlier that day: an interactive demo first, and every
    standable top lighter than what is around it.
  - **Open.** The two demo pages lack the last art fixes found in the engine capture: the town,
    https://claude.ai/artifact/Ak5KhJnX2RfoR2mQ1F739Q (v5), and the castle,
    https://claude.ai/artifact/XitTmR3c7vP9CBqpHggLc3 (`vk_town.py --demo`, `vk_castle.py
    --demo`, then republish to the same links, if the owner wants them). **The walls that seal
    both maps' ends are plain stone columns:** dress them with a building's end. Smaller known
    limits (`vk-kit.md`): the near water is 2.6 m deep at the camera's lowest, so the mirror
    shows the quay's face but not the fighters; a cypress-green streak where the notch fill
    mirrored a tree; the harbour's foam line stops 2 m short of its east wall; the sky plate is
    3.8 MB at 64 px/m; on a 56 m map the far layers barely move, so the variants show only on
    the nearer sea layer. The palette that sets the battlefield apart (three value bands) is a
    later edition, not built. The `_originals/` folders in six worktrees can go only on the
    owner's word, and so can the `vk-kit` worktree and branch.
  - **Where it is:** branch `claude/vk-map-import-v0132-292d95` (worktree
    `.claude/worktrees/tripo-cli-setup-login-59ba8b`), cut from `main` at v0.13.1. **Pushed**
    on the owner's "Yes, push" (2026-11-29): `main`, `LocalTimeScale` and origin moved to it.
    The art line (`claude/art-pilot-phase-1-8db562`) is at v0.13.0 and can fast-forward to
    `main`.
  - **Checks on the merged tree** (scratch `HOME`): import 0; `dotnet build` 0 warnings,
    0 errors; `MapContentCheck` OK (1306 checks, 299 tile kinds, both maps built, every world
    39/39); `RunWalkCheck` OK (2134 checks, 8 worlds); `BossFightCheck` OK (298 checks, 13
    bosses), run too because the map's visual builder serves every arena. The merge changes
    map data, tiles and that builder only; the other suites were not re-run.
- **v0.13.1 — the run map opens on the torn pages (2026-11-29).** At v0.13.0 the owner looked
  at the map and found it was not in the paper-torn style they had picked (OW-B). The pages view
  had been off by default since v0.11.4. They answered "Yes, make it default". The island's
  model is now kept for the whole run: a return to the map draws its first frame in 7 ms
  instead of about 190 ms (`MapGDD.md` §11a, KNOWLEDGE v0.13.1).
  - **Where it is:** branch `claude/game-prototype-completion-d9792d`, worktree
    `.claude/worktrees/sheik-shark-medical-city-1ade9e`, fast-forwarded to v0.13.0 first.
    **Pushed** on the owner's "Yes, push": `main`, `LocalTimeScale` and origin are at v0.13.1
    (`b0fb141`).
  - **What has to catch up:** the art line below is still at v0.13.0. Fast-forward it to
    `main` before landing anything else there. `vk-kit` came in through v0.13.2 (above), on a
    branch cut from `main`.
- **Branch `claude/art-pilot-phase-1-8db562`, v0.13.0** (v0.12.26 to v0.12.28 are docs only; worktree
  `.claude/worktrees/recruitment-shelter-map-4f6988`): `main`'s v0.12.21, the art pilot's two
  commits merged (v0.12.22), the `scale-64` session's branch merged (v0.12.23), and the
  `rika-anim` session's work merged twice (v0.12.24 the tool and five clips, v0.12.25 the
  hook-up). **Pushed twice on 2026-11-29 on the
  owner's word ("All yes" at v0.12.28; "merge and push the version to 0.13" at v0.13.0): `main`,
  `LocalTimeScale` (the main checkout) and origin are at v0.13.0.** It is the branch the sessions' work
  is landed on, one at a time, on the owner's word, by whoever integrates. The version trio,
  `KNOWLEDGE.md`, `Migration.md`, `CLAUDE.md` / `AGENTS.md` and this file are the integrator's:
  a session commits unversioned on its own branch and hands its text over in
  `Docs/_handoff/<name>.md` (those files stay in the tree as each session's record).
- **v0.13.0, the milestone (2026-11-29; the owner: "Most sessions already completed their work.
  Now let's merge and push the version to 0.13").** Three finished branches landed in order:
  - **v0.12.29, the mugshot sets:** a face per HP band for every fighter, in the HUD, the Switch
    slot, the shelter board and the recruitment grid. Pomegraknight, PumpKing, Pixolotl and
    Sifu Pangda are approved by the owner; **Cleopastar's set stays until her art is reworked
    (the owner's TODO)**. Decided by the owner in that session: `critical` is the bawling
    face, `dead` the knocked-out one, every set faces right. On the owner's word that session
    also changed the fighters' design docs and removed the old mugshots.
  - **v0.12.30, the stun rule:** a fighter with a `stun` clip plays it from the end of the
    hit-stop when 0.3 s or more of the stun is left; shorter stuns, hit-stops, foes and
    Cleopastar hold the frame. Pixolotl, Pomegraknight, PumpKing and Sifu Pangda have a clip
    (the last two made with Rika on the owner's "Yes, 16 only").
  - **v0.13.0, the Vanilla Kingdom's foes:** crab A1, seagull S2 and the white poop (the
    owner's picks), animated with Rika; the boss crab is the crab at twice the size.
  Each hand-off says what is left: `Docs/_handoff/mugshots.md` §7, `stun-clip.md` and
  `stun-loops.md` ("Open, and follow-ups"), `vk-foes.md` ("Not done / left"). Rika has 62
  credits left. All eleven suites pass on the v0.13.0 tree (§2).
- **Landed 2026-11-29, on the owner's "Yes, land both": the world is 64 px per metre on a 1 m
  grid (v0.12.23).** Nothing changed in metres or seconds, and the view is the same: the camera
  rests at zoom 0.5 (`Units.ViewZoom`), a screen is still 36 m × 20.25 m. **The picture is the
  same, not sharper** — what changed is that art drawn at 64 px/m sits 1:1 on the world's
  pixels, and every position, shape and tile is on a grid twice as fine. Read
  `Tools/scale64/README.md` (the rules; the recipe for a branch cut before the change) and
  `Docs/_handoff/scale-64.md` (§5 the art that is now enlarged 2× and waits for a repaint; §6
  what is not done). **Not done there:** ground art for a 1 m step (the atlases are painted for
  the 2 m cell, so a 1 m step can show a seam); the map kit still composes on the 2 m plan; the
  map browser and the editor were opened once on the new grid and not driven by hand (painting,
  the effect painter, saving, the playtest); no capture at a 2× window. **Saved maps:** this
  build writes `user://maps_1m` and `user://tile_effects_1m.json` and only reads the older
  ones, so a checkout at v0.12.22 or older and this one do not see each other's later edits.
- **Landed with it (v0.12.24): Rika is the animation tool for a character that has a still**
  (the owner: "for the animation generation, let's use rika-ai.com instead of image-2.5 from
  tripo"). `Tools/rika/` (`rika.py` the API client and `keycheck`; `sheet.py` the reference
  going in and the keyed sheet coming out; jobs as data), five Pixolotl clips at 256 × 256
  (`hurt`, `overcharge`, `stun`, `swim`, `rewind`) and her bubble art from Unity, and
  `Docs/Art/RikaAnimation.md` — read its §0 (the verdict, and its advice for the crab) before
  animating anything. 142 Rika credits are left of 206 (8 per 256 px clip, three jobs at a
  time).
- **Landed 2026-11-29 (v0.12.25): Pixolotl is animated**, after the owner saw the pictures
  ("Pixolotl's looks good"). Her scene's AnimationPlayer is written from data by
  `Tools/rika/animator.py`; twelve clips; `PixolotlAnimCheck` (111) proves each state on the
  real body. Read `Docs/Art/RikaAnimation.md` §7 and §8 before animating the next fighter, and
  KNOWLEDGE v0.12.25. **Follow-ups, none done:** her animator has not been looked at inside a
  real run or played by hand; Pomegraknight's death clip never plays (his kit needs the three
  lines of `Pixolotl.OnDied`); her route markers and `ShowDebugRanges` are drawn over her in
  play; the cyan tint of E covers `overcharge` and `run`; her bubble art is unused; her scene
  loads eleven sheets (about 61 MB as RGBA; T40 has no budget for it); `SpriteFit` moves to
  `CharacterController` when a second fighter has sheets of two sizes; the stun loop waits for
  the owner (§4).
- **The owner's answers of 2026-11-29, given in the lead session's chat after the review page:**
  - "Crab A1 is good. Seagull s2, poop white one. Pomo mugshot good. Now can ask rola to
    generate anime for the foes" ("rola" read as Rika). Passed to `vk-foes`: A1, S2, the white
    poop; Rika animates the foes, the crab's walk first, up to 80 of the 142 Rika credits
    without asking again. Passed to `mugshots`: draw PumpKing, Pixolotl, Cleopastar and Sifu
    Pangda the same way; the face at 0 HP stays bawling until the owner picks.
  - "Yes all the concepts looks great. But I seriously doubt if in game effect can look the
    same, since separating and standardizing the components is going to be hard. Can you
    summon a new opus session to do this?" A new session, **`vk-kit`, on Opus 5.5**, was
    started from `beach-art`'s branch tip (`b282760`): it separates ONE concept into pieces,
    standardises them, builds a map and shows the owner the concept beside the in-game
    capture, with a plain verdict on the doubt (cap: 20 images). **`beach-art` is left asleep
    — do not resume it** (two writers on the same files); `Docs/_handoff/beach-art.md` is the
    successor's starting point and `Docs/_handoff/vk-kit.md` will be its own.
  - "As for 5 questions, 1,2,5 is fine I don't get point 3 and 4." The owner had answered 1
    and 2 on the review page (its database, read the same hour): **a stunned fighter plays the
    stun clip** (not the frozen frame), and PumpKing shoved out of his prison is **left as it
    is**. Also picked there: **the full-size originals go to `fableland/ArtOriginals/`**. **The
    stun change is not started:** the app's permission check refused a new session for it,
    because the owner had not asked for one in words, so it waits for the owner's "start it"
    (the brief: fighters only; a hit-stop still holds the frame; the flinch, then the loop,
    then the recovery; no loop for a very short stun; a fighter without a clip as today;
    `PixolotlAnimCheck`'s premise changes). `vk-kit` was told to make the originals' folder (the one
    write allowed in the main checkout, with `ArtOriginals/` added to the shared
    `info/exclude` first). The push (question 5) was asked again for a plain yes, because
    "fine" can be read both ways. The two house rules (3, 4) were explained again and are
    still open; the page holds a "No" for the light edge, tapped before the owner wrote that
    the point was unclear, so it is not taken as an answer.
  - *Corrected at v0.12.27:* v0.12.26 of this file read the owner's "1, 2 … is fine" as "keep
    the frozen frame" before the page's database had been read. Read the page before reading
    a short chat answer about it.
  - "All yes. Also for the standable part it should be lighter, for now. But we also can make
    future edition, for example, create a palate to distinguish the front battlefield and the
    decorations/background. Move to opus and try to generate an interactive demo for now."
    The three yeses answered: move `vk-foes` and `mugshots` to Opus (done with
    `set_session_model`, from their next turn); start the stun change in its own session
    (**`stun-clip`, on Opus 5.5**, cut from v0.12.27: fighters only, a before-and-after clip for
    the owner); push (v0.12.28, the line above). **House rule 3 is answered: a standable top
    is lighter than what is around it, for now.** The palette idea is in `Docs/IDEAS.md`.
    House rule 4 (nothing hangs into the fighting space) is still open. `vk-kit` was told to
    make its first deliverable an interactive demo the owner can open over Remote Control: a
    published page with the separated pieces as parallax layers and a camera that moves. The
    lead session cannot change its own model; the owner picks it in the model menu.
- **Usage, 2026-11-29 about 20:40 local:** the weekly Fable limit is **used up (100 %)** until
  2026-12-04 22:00 local; the weekly limit for all models is at 67 % and the 5-hour window was
  at 55 %. Sessions run on Opus 5.5 (`claude-opus-5-5`); a new session started from an Opus
  session inherits it. (At 08:55 the Fable figure was 91 %, and `vk-foes` and `mugshots` were
  moved to Opus with `set_session_model`.)
- **`vk-kit` is landed (v0.13.2, above).** Its branch `claude/vk-concept-to-game-c45803`
  contains `beach-art`'s branch; `beach-art` stays asleep and is not to be resumed. `vk-kit`
  used 30 images (600 Tripo credits; the counter read 1440 after its last run). The full-size
  originals are in `/Users/cyclops/fableland/ArtOriginals/` (kept out of git by `.gitignore`
  and the shared `info/exclude`). The sessions `scale-64`, `rika-anim`, `vk-foes`, `mugshots`,
  `stun-clip`, `stun-loops` and `vk-kit` are finished and landed; their worktrees and
  branches can go when the owner says so.
- **`mainpage-concept` is landed (v0.13.3, above):** branch `claude/mainpage-concept-d266c2`,
  worktree `.claude/worktrees/vk-foes-crab-redesign-06f308` (the app reuses old worktree
  folders for new branches: a folder's name says nothing about its branch). Its worktree and
  branch stay until the owner says they can go.
- **Set aside by the owner: the delete-save branch** `claude/eloquent-meitner-e0caf7`
  (`92f9985`, on v0.13.2; session *Save list: add a delete-save button*): a Delete beside each
  save in today's save list. The owner (2026-11-30): "Seems we don't need the delete-save branch
  anymore, if the new save method is implemented." It is not landed; the save book session takes
  its slot delete for the quill's overwrite. The branch stays until the owner says it can go.
- **`testing-mode` is landed (v0.13.4, above):** branch `claude/upbeat-mccarthy-4d93f9`,
  worktree `.claude/worktrees/upbeat-mccarthy-4d93f9`; they stay until the owner says.
- **Landed too:** *Build the new main page in the game* (v0.13.5, branch
  `claude/nervous-robinson-bcc8c3`, worktree `.claude/worktrees/nervous-robinson-bcc8c3`) and
  *Build the save book and the Endless darkness look* (v0.13.6, branch
  `claude/agitated-bell-645e4a`, worktree `.claude/worktrees/agitated-bell-645e4a`). **No session
  is out.** The owner's standing word (2026-11-30): "Keep an eye on the sessions, and merge and
  push them once finished". Every finished session's worktree and branch stays until the owner
  says it can go.
- **The owner's answers to the pilot's seven questions (2026-11-28):**
  1. **Beach look: C, closer to the concept's glow.** "We need to generate the background
     picture separately, give Tripo our concept map as input (I'd suggest first generate art
     concept for town, castle, foes and such, then let's review, then we send each concept
     picture and let image-2.5 to separate each components and make variants from them. Even in
     the background parallax is important, which means every features from the background
     needs to be separated. This design method should be universal to all realms."
  2. **Crab: C, change the design.** It faces right, tilted; the claw nearer the player is the
     bigger one; when it walks it tilts left and right.
  3. **Ledges: B** — driftwood decks and turf islands.
  4. **The five older `seashore*` maps: A** — the evening sky.
  5. **House rules for all nine worlds: 64 px per metre, and the grid 1 m, decoration too** —
     "everything is more fine-grained. This is a fundamental and systematic change and needs
     to be done asap." **Built: v0.12.23.** (The light cap on walkable tops and "nothing hangs
     into the fighting band" were not answered, and stand as the pilot left them.)
  6. **Phase 2: B** — the rest of the beach pieces, the seagull and its poop, plus the beach's
     run-map page.
  7. **Delete the old watercolour ground: yes. Boss crab: the new crab, simply enlarged 2×** —
     a boss look is not a priority.
- **Also asked that day:** each protagonist's mugshot set (one face per HP band) redrawn;
  animation generation tried on **rika-ai.com** instead of GPT Image 2.5, first on Pixolotl
  (five of her missing animations, 256 × 256).
- **Five sessions were started for them, each in its own worktree and branch cut from
  v0.12.22:** `scale-64` (landed, above), and `rika-anim`, `beach-art`, `vk-foes`, `mugshots`
  (still out, above).
- **Superseded by the answers:** "no town or castle piece is generated until the map plan is
  settled" (concept pictures of the towns and the castle are now asked for, for review); the
  pilot's flat handling of VK-B (answer 1); 32 px/m and the 2 m grid (answer 5).
- **Rulings that stand:** AI-made sprites may enter kits; **characters — foes too — keep one
  house style in every world, only maps take a realm's medium**; the Vanilla Kingdom has three
  areas (beach, towns, Vanilla City with its castle, where its boss is fought).
- **Read first for art:** `Docs/Art/RealmRepaintPipeline.md` (the pilot's pipeline: prompts,
  Tripo settings, tools, sizes, the ledger), `Docs/Art/BeachTileSet.md` (the style lock),
  KNOWLEDGE v0.12.16 and v0.12.17. The pilot's captures: `Docs/Art/StyleExploration/vkb/shots/`.
- **Concept art is not yet filed per realm on this branch** (`beach-art`'s branch moves it to
  `Docs/Art/Realms/<Realm>/`). Here all 78 previews are in one folder,
  `Docs/Art/StyleExploration/img/` (`<WORLD>-<LETTER>[-mjN].jpg`; the picks in `PICKS.md`).
  The full-size originals are git-ignored and exist only on disk, in
  `.claude/worktrees/sheik-shark-medical-city-1ade9e/Docs/Art/StyleExploration/_originals/`
  (215 files, 538 MB, the pilot's five sheets among them: `VKB-VK-GROUND`, `VKB-VK-WIDE`,
  `VKB-VK-SKY`, `FOE-VK-CRAB`, the unused `VKB-VK-CRAB`; a second copy of those five is in
  `.claude/worktrees/agent-a55a787814459bcfb/…/_originals/`). `beach.py` and `build_foes.py`
  rebuild the kit from them and skip without them. **Do not remove either worktree before the
  originals have a durable home.**
- **API keys:** `.secrets/` in the main checkout (`/Users/cyclops/fableland/.secrets/rika_api_key`),
  ignored by `.gitignore` and by the repository's `info/exclude` (KNOWLEDGE v0.12.22).
- **Tripo:** the pilot spent 5 images, 100 credits (2535 → 2435); the month's free images are
  gone, so every GPT Image 2.5 image costs 20 credits. The app's browser pane was signed out
  from 2026-11-28 22:40 until the owner signed in again on 2026-11-29 (about 04:33, from
  `beach-art`'s session); `beach-art` reported 2270 credits after its four concepts. Image caps
  given to the sessions: `beach-art` 30, `vk-foes` 12, `mugshots` 12 — the owner is asked
  before any is exceeded.
- **Usage (2026-11-29, 07:40 local):** the weekly Fable limit stood at 71 % with five and a
  half days to its reset (2026-12-04, 22:00 local), and Fable is the only model that works in
  the desktop app here (§5). The sessions were told to work lean: no subagents, small commits,
  a stop at each owner review.

## 1. Where the work is

- **Branch `claude/game-prototype-completion-d9792d`, v0.12.21**, twenty-seven commits and two
  merges on top of v0.11.0. `main` and `LocalTimeScale` were fast-forwarded to it (v0.12.21)
  and pushed on 2026-11-28. On 2026-11-29 the branch was fast-forwarded to v0.13.0, and it
  holds v0.13.1 (§0). Worktree: `.claude/worktrees/sheik-shark-medical-city-1ade9e`.
- **`main` and `LocalTimeScale` were fast-forwarded to v0.12.15 and pushed to `origin` on
  2026-11-28** (the owner: "本地顺手就push吧" — the first push since v0.11.0). `LocalTimeScale` is
  the main checkout, `/Users/cyclops/fableland`; the owner's uncommitted `project.godot` edits
  and untracked art there were kept as they were. The owner asks for each fast-forward and
  push. If a new session's worktree starts older than v0.12.21, first run
  `git merge --ff-only claude/game-prototype-completion-d9792d`.
- **The art pilot (VK beach in VK-B, phase 1) was merged at v0.12.22** on branch
  `claude/art-pilot-phase-1-8db562` (§0); its own branch `worktree-agent-a55a787814459bcfb`
  (v0.12.16–v0.12.17) is now contained in that one.
- The owner's Godot editor (and a running game) was open on
  `.claude/worktrees/game-map-editor-ui-b1ced6`: v0.10.9 plus the old **uncommitted** swimming
  edits. v0.11.1 supersedes them. **Never commit them**, because they read `Input` directly and the
  player's keys would swim the boss. To see the new work, open the session worktree in Godot, or
  merge the branch into the one the owner runs (ask first).
- **Not in git, only on disk:**
  `.claude/worktrees/sheik-shark-medical-city-1ade9e/Docs/Art/StyleExploration/_originals/`
  (466 MB). It holds the full-size Tripo images, including the 16 `KIT-*.png` that
  `Tools/overworld_art/build_kits.py` cuts the overworld page kits from. Back it up before that
  worktree is removed.
- **Worktrees this session made, all merged or empty** (remove only with the owner's OK):
  - `agent-a0feba80d7732ab82` (VFX)
  - `agent-a272b2cf0b2e74806` (audio)
  - `agent-a679b849bac4d2de6` (maps)
  - `agent-a7d1fdec8e4ff2493` (overworld)
  - `agent-a8a04a0d965c1fa02` (integrator)
  - `agent-acf48b0d9f4c33cbf` (shell; died before writing anything)

## 2. What exists now

| v | Commit | What landed | Read before touching it |
|---|---|---|---|
| 0.11.1 | `d94b4c5` | A fighter swims in every soft volume, through `Controls` (a boss swims on its own pad) | `MapCreation.gdd` §2.2a |
| 0.11.2 | `10581c8` | **Cue bus**: gameplay raises named moments and never names an effect. Per-body hit-stop. `FeelDirector` adds shake, kick, punch and the hit flash. Pomegraknight is wired as the reference kit | `Docs/Feedback.gdd` (§6 = the cue vocabulary), `Docs/Tech/T10` §4b |
| 0.11.3 | `4cf7465` | Every shipped map is reachable. Cloud Court is the Palace of LOOING's high ground. Zone 6 deals maps from the run's own worlds, drained by a VOID treatment | `MapGDD.md` §2, §7 |
| 0.11.4 | `a7fad6c` | Overworld as **torn storybook pages**: a third map view (off by default), a page kit per world, a demo | `Docs/Art/OverworldStyle.md`, `MapGDD.md` §11a |
| 0.11.5 | `9a7972f` | Style exploration archived: 78 concept previews, `REVIEW.md`, the pick gallery, research digests R1 (audio) and R2 (VFX/feel) | `Docs/Art/StyleExploration/README.md` |
| 0.11.6 | `1fdd7f7` | **VfxDirector**: every cue drawn in its owner's art medium (ten media), pooled and budgeted | `Docs/VFX.gdd` |
| 0.11.7 | `d4c48ec` | **AudioDirector**: all sound and music synthesised from data, 14 music profiles, intensity stems, a combo ladder in the realm's scale. Also the GDD-vs-code audit | `Docs/Audio.gdd`, `Docs/Research/AUDIT-v0.11.1.md` |
| 0.11.8 | `9f97e87` | This hand-off | — |
| 0.12.0 | `1490004` | **Zone 6 is a stage that rotates; realms have laws.** Two variants — the Void Frontier (gravity ladder, the Unwritten's Styx Tide) and Avīci (the five poisons' seals, Māra). Gates are mini-bosses whose defeat the run survives. Wulin's Qinggong. One rules record (`ArenaRules`) applied to every body. Twelve boss rows on the stand-in kit. Art direction confirmed (cyanotype / nagtang) | `Docs/Zone6.gdd`, `MapGDD.md` §2.3, §7 |
| 0.12.1 | `219bfed` | **The Ferryman and the Asura of Wrath on their own kits** (`Zone6BossFighter`; sprites; Undertow, obol toll, Skiff Ram; flurry, Wrath Fire, vajra, Rising Wrath) | `Zone6.gdd` §4.1, §5.1, `FOES.gdd` §8.7 |
| 0.12.2 | `1350e9d` | **The dark leader is each variant's final boss** (TBD #1 closed by the owner). **Māra's full design, proposed for review:** the Wheel of Becoming, the human realm as the only interval, the last 5 % falling only there, his kit, arena, look and build plan. Docs only | `Docs/Mara.gdd` |
| 0.12.3 | `7afe440` | **Māra built** (`Mara.gdd` steps 1–2, the owner's "先做…占位先"): the **Wheel of Becoming** as his signature (rests, skips, stacks, the realms' modifiers, the lock, the Last Turn, Liberation, the Offering) and **his own kit** (Claw Rake, Noose, Hand of the Wheel, every realm's arrival strike, Doubt's false tells, Delusion's images). Placeholders drawn in code; **art prompts written, not generated** | `Docs/Mara.gdd` §13.4, `Docs/Art/MaraArtPrompts.md` |
| 0.12.4 | `2774457` | **The audit's bugs that could end or stall a run, and kits back to their GDDs** (Part 2 #11–#17): resolution invincibility held by sources (Pixolotl's Shift), the Eidolon Shelter's dead end, Yukai's Rope letting go, Cleopastar's star jump, damage credited to Pangda's blows and to thrown stars and heads, the Fire Tornado replacing Slash 1 and spinning in place, the seagull's puddle and dash; the Asura's flurry lands every arm. New **`FlowCheck`**, each fix broken once | `Docs/Research/AUDIT-v0.11.1.md` Part 2 (its status line), KNOWLEDGE v0.12.4 |
| 0.12.5 | `a419a6a` | **The player is told what happens**: a Controls card in the pause menu and a key line under the countdown; rewards named in the toast (and the day's notes kept for the summary); wonder cores on the map; each fighter's own face in the portrait and the Switch slot, the magazine as pips; the run-over screen names the dark leader | `Docs/Research/AUDIT-v0.11.1.md` Part 2 status |
| 0.12.6 | `b149cca` | **The shell, and the road between fights**: a real Settings screen (comfort + volumes, saved beside the slots), Quit on the title, a beat before RUN OVER, the map's mist on by default, debug tools only in a debug build; fifteen "?" events (stray storybook pages) with costs, prices — wonder cores' first use — and stats | `NODES.gdd` §6.1, `Feedback.gdd` §7 |
| 0.12.7 | `c2424c8` | Collection's grace stops the ambient spawner; a benched fighter's item cools down at the bench rate | NODES §3.3, §4.1 |
| 0.12.8 | `3052f28` | **The wonder items live — all fourteen, each with a source.** One `ItemLedger` (perish, enchantments, plots, VOID phantoms, mushroom days) written by `RunState.Items.cs`; DD's creature, the mushroom, the Feather's rewind button, the Claw's loot-crack-throw, Possession passives from the backpack; five new events | `ITEMS.gdd` (status block, each *Built* note, §9 v0.12.8), KNOWLEDGE v0.12.8 |
| 0.12.9 | `51722a3` | **Recruitment, and the shelter as a walkable room** (from the `recruit-shelter` session, `13f097d`, merged): a run starts with its home protagonist alone and each realm's 4-1 recruits that realm's own; the shelter is a side-view room whose stations (road, team board, lantern, campfire, whetstone, anvil) replace the buttons; three shelter bugs fixed in passing | `NODES.gdd` §3.1, §4.5, §5.0, KNOWLEDGE v0.12.9 |
| 0.12.10 | `092ec07` | **The plantation and the enchanting altar** stand in the hub's room: sow and harvest, enchant Possession with the Blessing of Shieldon, each through its own panel | `ITEMS.gdd` §4.3, §7.1, `NODES.gdd` §5.0, KNOWLEDGE v0.12.10 |
| 0.12.11 | `be10b44` | **PumpKing's ultimate, the Black Prison** (from the `pumpking-ult` session, `370d1cd`, merged): a 3 m prison ≤ 8 m away, 1 s warning, 4 s of half speed, half jumps, silence and a 3 m sight cap on the other side, pumpkins every 0.5 s, a free recast that blinks him in for a 100-damage blast; crowd control (slow, low jump, silence, sight cap) as a reaction every target takes | `PumpKing.gdd` (Q, how it is built, decisions), `FOES.gdd` §crowd control, `Feedback.gdd` §6.6, KNOWLEDGE v0.12.11 |
| 0.12.12 | `de2e5ef` | **THE VOID darkens a fight**: held, F blinds every foe for 10 s (a sight cap of 0, foes arriving in the dark included), surviving a switch — the last item behaviour | `ITEMS.gdd` §7.2 *Built* |
| 0.12.13 | `f705cf9` | **The owner's answers**: the Black Prison is as wide as a slowed fighter needs its whole 4 s to walk out of (19.1 m; its 3 m heart keeps the blast, the mouth and the pumpkins), a prisoner does not see its border; a silenced fighter uses no item; each fighter's ult ring is their own and survives the fight's end (saved) | `PumpKing.gdd` (Q, *The owner's answers*), `ITEMS.gdd` §3.3, `NODES.gdd` §3.3, KNOWLEDGE v0.12.13 |
| 0.12.14 | `a7cbf6b` | **The owner's style picks** — one direction per world (VK-B, SL-A, BM-A, HC-C, TD-C, PL-A, KH-C, TF-B, CC-B; OW-B for the overworld), recorded with what they leave open. Docs only | `Docs/Art/StyleExploration/PICKS.md` |
| 0.12.15 | `9f307bc` | **The Black Prison is 8 m** (the owner: the rule's 19.1 m was too big); pushed with `main` and `LocalTimeScale` | `PumpKing.gdd` §Q |
| 0.12.16–17 | `8ac29c6`, `391ad1b` (branch `worktree-agent-a55a787814459bcfb`, not merged) | **The art pilot, phase 1:** the beach slice repainted in VK-B (ground, two ledges, the campfire, sun, clouds, a far sky) and the crab in the characters' style with seven animations; the repaint pipeline written for the other worlds | `Docs/Art/RealmRepaintPipeline.md`, `BeachTileSet.md` (on that branch) |
| 0.12.18 | `883c7c5` | **The realm system, designed with the owner** — sub-realms joined to the battlefield by (anchor, anchor, ratio); who crosses; no cross-realm attacks in v1; the window and lenses; the dreamcore sound; the Black Prison and the tsunami as its first users; BOSS PumpKing's ult. Docs only | `Docs/Realms.gdd`, `Docs/Tech/T50-REALMS.md` |
| 0.12.19 | `006455e` | **BOSS PumpKing casts his ult** (realm build step 1): a boss's ring fills +10/s and +5 per damage dealt or taken (a hit now credits its attacker); his brain opens the Black Prison 5 m ahead of the player's movement, closes in when out of reach, recasts the moment it forms | `Realms.gdd` §13, `FOES.gdd` §8.3 |
| 0.12.20 | `612f592` | **The realm core** (realm build step 2, first half): `Realm` / `RealmInstance` / `BodyPlacement` / `RealmTable` — sub-realms as far-off spaces joined by (anchor, anchor, ratio); membership by position; going in (nudged inside, nearest open spot) and out (border, close, ride timer; sideways nudge, the map's edge, a 0.5 s grace); no nesting; the realm filter where lookups ignore distance; objectives immune. New `RealmCheck` (28) | `T50-REALMS.md`, `Realms.gdd` §16 |
| 0.12.21 | `4075aff` | **The Black Prison is a sub-realm** (realm build steps 2 and 3): the arena builds every realm its fight's owners can open from map documents before the countdown (`ArenaRealmSpaces`); the camera held to a space's art inside, a window onto it outside (`RealmView`, `RealmWindow`); the prison opens `realm.kh.black_prison` (patch `Maps/Realms/kh_black_prison.json`): everyone in the circle pulled in, his enemies silenced, nothing else; pumpkins at random in the patch; the recast blinks him in through `Admit`. Foes drop a player in another realm at once. Screenshots sent | `Realms.gdd` §12, `PumpKing.gdd` §Q (v1.6), `T50-REALMS.md` §6, §8, KNOWLEDGE v0.12.21 |
| 0.12.22 | `127f3b0` | **The art pilot joins the line** (a merge): v0.12.21 and the pilot's v0.12.16–17 as one tree; the owner's answers to the pilot's seven questions recorded; `.secrets/` ignored | §0, KNOWLEDGE v0.12.22 |
| 0.12.23 | `b98a867` | **64 px per metre on a 1 m grid** (the `scale-64` session's branch, merged): `Units.PixelsPerMeter` 64 with the world camera at zoom 0.5; map format 3 and `MapGridUpgrade`; footprints doubled, `autotileSpan` 2 for atlases painted on the 2 m cell; typed pixel numbers in world code became metres; effects meet the world in `VfxDirector.WorldScale`; saved maps go to `user://maps_1m`; `Tools/scale64/` | `Tools/scale64/README.md`, `Docs/_handoff/scale-64.md`, KNOWLEDGE Conventions and v0.12.23 |
| 0.12.24 | `49a9882` | **Rika animation, tried on Pixolotl** (the `rika-anim` session's branch, merged): `Tools/rika/`, five 256 px clips her kit had no art for, her bubble art from Unity, the write-up and verdict. Art, tools and docs; no clip is played yet. Also: the boss check's unsteady "black prison on foes" probe fixed (it failed 1 run in 6) | `Docs/Art/RikaAnimation.md`, KNOWLEDGE v0.12.24 |
| 0.12.25 | `0960b4a` | **Pixolotl is animated** (the `rika-anim` session's hook-up, merged): twelve clips written into her scene from data by `Tools/rika/animator.py`; `SpriteFit` for sheets of two sizes; hurt from the flinch frame, dead from `Died`; `PixolotlAnimCheck` (111) | `Docs/Art/RikaAnimation.md` §7–§8, `40-QA.md` §(2), KNOWLEDGE v0.12.25 |
| 0.12.26–28 | `4dcb14c`, `1875bfc`, — | **The owner's picks of 2026-11-29 recorded** (docs only): crab A1, seagull S2, white poop, Pomegraknight's faces approved, the four town and castle concepts approved; the `vk-kit` session on Opus takes the concept-to-game work over from `beach-art`; v0.12.27 corrects the stun answer (the owner picked "play the stun clip") and records the originals' folder; the stun change waits for its own session | §0, §4 |
| 0.12.29 | `be797af` | **A fighter's face follows its HP** (the `mugshots` session's branch, merged): six faces per fighter by HP band, `MugshotTable`, `Mugshots`, the sheet cutter; four sets approved, Cleopastar's a TODO | `Docs/_handoff/mugshots.md`, `50-ART-AUDIO.md` §4, KNOWLEDGE v0.12.29 |
| 0.12.30 | `7a09f55` | **A stunned fighter plays its stun clip** (the `stun-clip` and `stun-loops` branches, merged): the 0.3 s rule; four fighters have a loop; `SpriteFit` on the base class | `Docs/Art/RikaAnimation.md` §8 and §11, `Docs/_handoff/stun-clip.md`, KNOWLEDGE v0.12.30 |
| 0.13.0 | `46149ec` | **The Vanilla Kingdom's foes, redrawn and animated** (the `vk-foes` branch, merged): crab A1, seagull S2, the white poop, Rika clips, the boss crab at twice the size; foe sizes in metres in `build_foes.py`. **The milestone, pushed** | `Docs/_handoff/vk-foes.md`, KNOWLEDGE v0.13.0 |
| 0.13.1 | `b0fb141` | **The run map opens on the torn pages** (OW-B, the owner's "Yes, make it default"); the island's model is kept for the run, so a return to the map costs 7 ms instead of about 190 ms; `RunWalkCheck` checks every return. Pushed | `MapGDD.md` §11a, `OverworldStyle.md` §8, KNOWLEDGE v0.13.1 |
| 0.13.2 | `2bbf5c6` | **The Vanilla Kingdom's harbour town and castle sea wall, with live water** (the `vk-kit` branch, merged): `WaterFx` (sea, ripple, foam, mirror) asked for by a tile's `waterFx` prop; `Maps/harbour_town.json` (every band) and `Maps/castle_sea_wall.json` (a second VK boss arena); the Town and Castle tile sets with 22 sea-thing variants; the per-layer separation pipeline. Pushed | `Docs/_handoff/vk-kit.md`, `RealmRepaintPipeline.md` §10, KNOWLEDGE v0.13.2 |
| 0.13.3 | `1939533` | **The main page and the save book, as concepts** (the `mainpage-concept` branch, merged): MP-D2 as layers (grey and coloured continent, five fighters, the VOID king at rest and smiling, the quill, six world pages), the save book SB-A, the DRAFT `Docs/MainPage.gdd` with the owner's fourteen briefs. No game code. Pushed | `Docs/MainPage.gdd`, `Docs/_handoff/mainpage.md`, KNOWLEDGE v0.13.3 |
| 0.13.4 | `0a7591b` | **Testing mode** (the `testing-mode` branch, merged): DBG → TEST opens a setup of any fight (place, boss, map, rules, zone 6, a team of up to five, backpack, day, foe level, seed) played as the run's own fight in a sandbox run that never saves; presets and the last fight in `user://testing/`; `TestingCheck`. Pushed | `Docs/TestingMode.gdd`, `Docs/_handoff/testing-mode.md`, KNOWLEDGE v0.13.4 |
| 0.13.5 | `de5c65c` | **The title page, first playable** (the main page build's branch, merged): the continent's six zones, each realm taking its colour back on hover, the VOID king's smile and a spiral cursor over the typhoon; zone 6 continues the save written last; the icon row and Quit; `MainPageCheck` | `Docs/MainPage.gdd` §6, `Docs/_handoff/mainpage-build.md`, KNOWLEDGE v0.13.5 |
| 0.13.6 | `8b8abbe` | **The save book and the look of Endless darkness** (the save book's branch, merged, wired to zone 5): three cycling pages written with the page's curl, the quill (new game, overwrite), the world bubble and the unlock rule, games begun in any open world, the SEED tag, the lamp's dark look; `GameProgress`; a Testing fight kept out of the record; `SaveBookCheck`. Pushed with v0.13.5 | `Docs/MainPage.gdd` §5b, `Docs/_handoff/savebook.md`, KNOWLEDGE v0.13.6 |
| 0.13.7 | `ea81273` | **Zone 6 with nothing to continue opens the save book** (the owner's "Yes, the book"): on its first page, or on a broken last save's smudged page; `SaveBook.Open(host, slot)`. Pushed | `Docs/MainPage.gdd` §6, `40-QA.md` |
| 0.14.0 | — | **v0.13 closed; v0.14 begins** (the owner: "Main page and save page all done"): the version trio and §0 rewritten as the next chat's starting point | §0 |

**Checks.** All are headless, each with a scratch `HOME`; commands are in `40-QA.md`. Counts at v0.13.0, all passing; map content re-run at v0.13.2, boss at v0.13.4; run, audio, flow, recruit + shelter and testing at v0.13.6, with the title page and the save book new (all passing):

| Check | Scene | Count |
|---|---|---|
| Feedback | `Scenes/Feedback/FeedbackCheck.tscn` | 251 |
| VFX | `Scenes/Feedback/VfxCheck.tscn` | 1301 |
| Audio | `Scenes/Feedback/AudioCheck.tscn` | 1108 |
| Map content | `Scenes/MapCreation/MapContentCheck.tscn` | 1306 at v0.13.2, 299 tile kinds (the water shaders' self-test, the harbour and the castle sea wall; 1173 at v0.13.0, the grid-upgrade self-test since v0.12.23) |
| Boss | `Scenes/Bosses/BossFightCheck.tscn` | 298 (the Black Prison as a sub-realm on the real patch, its view and window; BOSS PumpKing's ult; ~2 min) |
| Title page (new, v0.13.5) | `Scenes/Dev/MainPageCheck.tscn` | clean (no count printed) — every zone's probe, the protagonists' pictures answering for their realms, hovers, clicks (zone 5 opens and closes the save book since v0.13.6), zone 6 with no save and a broken one, `LastWrittenSlot` |
| Save book (new, v0.13.6) | `Scenes/Dev/SaveBookCheck.tscn` | 116 headless (127 in a window with `--shots`) — pages, the quill, the overwrite question, new games and the unlock rule, a non-VK home saved and loaded, the seed tag, the lamp (`40-QA.md`) |
| Testing (new, v0.13.4) | `Scenes/Testing/TestingCheck.tscn` | 90 at v0.13.6 (a test fight never feeds the record; 89 at v0.13.4) — setups played as the run's own fight in a sandbox run (a boss with a chosen protagonist among them), presets and the last fight, every way back to the setup, the player's save held in slot 2 and found untouched; five mutants caught |
| Zone 6 | `Scenes/Run/Zone6Check.tscn` | 115 |
| Run | `Scenes/Run/RunWalkCheck.tscn` | 2134 at v0.13.2 (the two new VK maps, +23); 2111 without `--saves` (v0.13.1: every return to the map in the walk opens on the torn pages and keeps the island, +72; 2039 at v0.13.0; the ult rings walk; every boss arena builds the prison before the fight; 2005 at v0.12.1 with `-- --saves=<copy of the owner's slots>`) |
| Flow (new, v0.12.4) | `Scenes/Run/FlowCheck.tscn` | 100 (the mugshot bands since v0.12.29; 88 at v0.12.13) — the audit's Part 2 fixes on real bodies, the HUD's faces, settings, events, the wonder items' lifecycles, DD, item passives, THE VOID's darkness, no item while silenced |
| Realms (new, v0.12.20) | `Scenes/Run/RealmCheck.tscn` | 36 — the realm core on test patches, adoption, `Admit`, a respawn let go (`40-QA.md`); ten + four mutants |
| Fighters' animators (new, v0.12.25) | `Scenes/Dev/PixolotlAnimCheck.tscn` | 240 (four fighters through a stun since v0.12.30; 111 at v0.12.25) — her library and every state on the real body; `-- --shots=dir` in a window for pictures |
| Recruit + shelter (new, v0.12.9) | `Scenes/Run/RecruitShelterCheck.tscn` | 418 at v0.12.10 — homes, the starting roster, recruits at the capitals, saves keep their roster, the station table, every station against the exits rule, each kind of shelter walked with the keys, the plantation and the altar used (`-- --shots=dir` in a window for pictures) |

**Look and listen without a fight:**
- `Scenes/Dev/VfxGallery.tscn`
- `Scenes/Dev/AudioAudition.tscn`
- `Scenes/Dev/OverworldArtDemo.tscn`

## 3. Not done — in the order the owner's request implies

**Next, agreed 2026-11-28:** the realm build order, `Realms.gdd` §16 — (1) ~~BOSS PumpKing casts his
ult with the boss ring~~ done v0.12.19; (2) ~~the realm core~~ done v0.12.20–21; (3) ~~the Black
Prison as a sub-realm~~ done v0.12.21; **(4) the tsunami as the first weather realm** (its numbers
are TBD #88: ask the owner first); (5) lenses, the dreamcore sound, items and other weathers. Small
and ready: the window's far scenery (a second set of a space's far layers bound to the window's
camera, T50 §6). In parallel, the art pilot's phase 2 once the owner answers its questions (§4).

**The big pieces left after v0.12.7** (each needs design calls; the audit's Part 2 numbers):
- **Realm bosses (#10):** recruiting works since v0.12.9 — a run starts alone and a realm's 4-1
  recruits that realm's own — but every realm's 4-1 is still fought as BOSS PumpKing. BOSS
  variants of Cleopastar, Pixolotl, Sifu Pangda and Pomegraknight are the next step.
- **Ultimates (#5):** PumpKing's is built (v0.12.11, the Black Prison); the other four still do
  nothing on Q. Every other character GDD defers its ultimate, so write the designs first
  (TBD #21). Since v0.12.13 each fighter's ring is their own and is kept from fight to fight.
- **Items (#19): done** — v0.12.8, their shelter screens in v0.12.10 (the plantation and the
  enchanting altar), THE VOID's darkness in v0.12.12 (on the Black Prison's sight cap).
  Also open: rolled 60–140 % inheritance on harvests, the mushroom's outcome (f), and the
  phantom's BOSS fight (a −25 % HP touch stands in). `ITEMS.gdd` marks each.
- **Zone 6:** the other eight guardians, and the Unwritten's Borrowed Shapes and Blank Page
  (item 6 below).
- **Feedback for the four other kits** (item 1 below).

1. **The other four kits' feedback.** Cleopastar, Pixolotl, PumpKing and Sifu Pangda raise almost
   no cues. Through the fallback they get their home medium's generic effects and sounds.
   - **Work order:** `AUDIT-v0.11.1.md` Part 1, 161 rows, one per gameplay moment, with file → method and geometry.
   - **Hard spots:** its §1.12.
   - **New cue words** the audit proposes must be added to `Feedback.gdd` §6 first: `ba.cast`, `ba.throw`, `ba.reload`, `status.shielded`, `shield.break`, `passive.*`, `zone`, `storm`, `wave.start`, item `cast`/`proc`/`drag`.
   - Then add rows in `VfxTable` / `SfxTable`. Art direction: the signature-effect sections of `VFX.gdd` and `Audio.gdd`.
   - Remove the five direct `ShakeCamera()` calls (4 in Sifu Pangda, 1 in Pixolotl).
   - Audio memory will pass its 8 MB budget once the kits are wired; the owner must choose a policy (§4).
2. **Gameplay bugs from the audit** (Part 2) — **#11–#17 fixed in v0.12.4**, each reproduced
   and pinned by `Scenes/Run/FlowCheck.tscn`; Collection's grace spawns and benched item
   cooldowns fixed in v0.12.7. Still open: Pixolotl's magazine reloads only from empty (her GDD
   is silent: a design call).

3. **Shell polish** (audit Part 2 #1–4, #6, #20). **Mostly done in v0.12.5–v0.12.6**: the
   Controls card, rewards named, cores shown, faces and magazine pips, debug tools gated, a
   Settings screen, Quit, the mist, a beat before RUN OVER. Still open from the list below: a
   shared paper-and-ink `Theme` (art), and a sound or flash for a refused attack.
   - A controls card built from the `InputMap`.
   - Rewards named by the arena and shown by the HUD.
   - Wonder cores shown, display only.
   - The debug UI only in debug mode; nothing restarts a run without asking.
   - The HUD shows the magazine, a consistent switch slot and a face per character.
   - A Settings screen for `FeedbackSettings` and the four volumes, persisted under `user://`. It must honour `SaveGameService`'s redirection, so checks never write the owner's folder.
   - Quit; a short beat before RUN OVER; one shared paper-and-ink `Theme`.
   - Caveats to read first:
     - "A full-screen background `Control` eats clicks"
     - "Folding a UI panel"
     - "A bare-key InputMap action swallows…"
     - "Debug roster selection must relinquish GUI focus"
     - "Testing anything that writes to `user://`"
     - "An unreadable save slot is not an empty save slot"
     - "The HP bar is block-based"
4. **`arena.enter` should report the realm on screen** (TBD #50). *Zone 6's half is done
   (v0.12.0): it reports its variant at the drained lightness.* Left: the tag becomes
   `MapRealm.Of(map)`, so Cloud Court reports `CC` and gets its enamel effects and music.
6. **Zone 6's kits** (TBD #64).
   - **Built:** the Ferryman and the Asura of Wrath (v0.12.1) and Māra (v0.12.3), each a
     `Zone6BossFighter` in `Scripts/Bosses/Zone6/`. The other nine field BOSS PumpKing's kit
     under their own rows.
   - **Next:** the other eight guardians and poisons, and the Unwritten's Borrowed Shapes and
     Blank Page. Their designs are in `Zone6.gdd` §4.1 and §5.1. The concept art is
     `Z6-VF-2…5` and `Z6-AV-1, 3…5`; there are no keyed sprites yet.
   - **Māra's step 3:** Fable reviews `Docs/Art/MaraArtPrompts.md`; then generate the art in
     Tripo; then key the sheets and swap out the placeholders (`MaraFigure`, the backdrop in
     `WheelOfBecomingField`). Also left: his arena `Z6-AV-F` as a map, his music profile, and
     the run-over screen naming the dark leader (it still says "defeated the dark leader").
   - **A known gap, not changed:** the Asura's Six-Arm Flurry shoves on every arm, so the
     player's post-hit grace lets only its first arm land. See KNOWLEDGE v0.12.3, "A blow of
     several hits against the player: only the last may shove".
   - **Read first:** `FOES.gdd` §8.7, `Zone6.gdd` §8–§9, and the v0.12.1 and v0.12.3 caveats
     in `KNOWLEDGE.md`.
5. **Nobody has watched or listened to anything.** Play in the real renderer, then tune the data:
   - `FeedbackTable` / `FeelTable`: light hits barely shake; the flash colour.
   - VFX: mark sizes (4–23 px) and ambience; status loops are timid.
   - Audio: levels; Starland's "pure tones", the Palace's low-pass, the boomy HC/VOID mixes.
   - Audio: with sound on (`FABLELAND_AUDIO=trace`) the run check reports 38 first sounds of an arena dropped while its sound bank renders. Not investigated.
   - Open TBDs from this session: #36–#61 in `10-DESIGN.md` §6.

## 4. Waiting on the owner

- **The review page (made 2026-11-29, at the owner's request — session results cannot be seen
  over Remote Control):** https://claude.ai/artifact/KeG54TxRRKSCFMycLAXmYF — fifteen
  questions with their pictures: the crab (A1–B3), the seagull (S1–S3) and its poop;
  Pomegraknight's faces and the face at 0 HP; the four town and castle concepts; where the
  full-size originals live; the stun clip; PumpKing shoved out of his prison; the two house
  rules; pushing to GitHub. The owner's picks are saved in the page's database (collection
  `answers`, document `owner`; read it with `ArtifactData` `get`) and are then passed to the
  session that waits for each.
- **The art pilot's seven questions — answered 2026-11-28** (§0). From question 5, the light
  top is answered (2026-11-29: "for the standable part it should be lighter, for now"); nothing
  hanging into the fighting band is still open. The Vanilla Kingdom's lock has both
  (`BeachTileSet.md` §2, §4).
- **From the sessions (2026-11-29):** where the full-size art originals are to live (538 MB,
  git-ignored, in one worktree — `beach-art` asks for a durable folder); whether a stunned
  fighter plays a `stun` loop (a stunned body holds its frame today — `rika-anim`'s note); the
  owner's review of `beach-art`'s four town and castle concepts.
- **Realm open questions** #88–#95 (`10-DESIGN.md`): the tsunami's numbers, the weather catalogue,
  lenses, a time ratio, portal skills, nesting, hearing the inside, the VOID's space.
- **The Black Prison as built (v0.12.21), raised with the owner:** with the cast range and the
  radius both 8 m, PumpKing is always in his own circle when he casts it, and is pulled in unless
  he steps out in the 1 s warning (kept as "anyone in scope"; a longer cast range would let him
  watch from outside). Also decided for him to overrule: invincibility does not keep a body out;
  pumpkins grow within 85 % of the exit border. Seen at v0.12.24: a foe caught with him can
  shove a standing PumpKing over the border and out of his own prison (1 cast in 120 in the boss
  check's staging) — the rule as written, whoever crosses the border leaves.

- **Style picks — made 2026-11-28**, recorded in `Docs/Art/StyleExploration/PICKS.md` (and in the
  gallery's database, collection `picks`, doc `owner`): VK-B, SL-A, BM-A, HC-C, TD-C, PL-A, KH-C,
  TF-B, CC-B, OW-B. Nothing shipped is repainted yet; the first repaint is on the pilot's
  branch (§0). Of what gated a repaint:
  - whether AI art may enter kits — **answered: yes**;
  - which world to pilot first — **answered: one world as the reference; the Vanilla Kingdom**;
  - fighters' one house style — **answered: yes, and foes too**;
  - grid collision versus painterly art — **answered: the grid is 1 m, decoration too** (built v0.12.23);
  - 32 versus 64 px/m — **answered: 64 px per metre** (built v0.12.23).
- **Overworld pages:**
  - is this the direction, at this fidelity?
  - should it be the default view? — **answered 2026-11-29: yes** (built in v0.13.1);
  - may the realm's seat symbol be about 2× its size (reserve a lot for it)?
  - which next improvement comes first (`OverworldStyle.md`)?
- **Provisional calls used everywhere:** Cleopastar → Starland (poster style) and Sifu Pangda → Banboo Maze (ink), for both effects and sound.
- **VFX:**
  - the i-frame blink fix in `CharacterController` (kept);
  - the kit's debug cone outline still drawn under slashes;
  - light-hit shake almost invisible;
  - the VOID and Cloud Court styles have no art bible.
- **Audio:**
  - listen and retune;
  - UI sounds use the beach's watercolour medium;
  - memory policy once kits are wired: party-only cache, or a bigger budget.
- **`seashore_5`** needs a second Level Goal marker before it can serve as a boss arena.
- **Māra** (`Mara.gdd`). Built in v0.12.3 as designed, so the six questions in §14 are still
  his to answer:
  - his name;
  - the last-5 % finish;
  - the Offering;
  - what five gates won should buy;
  - the story frame;
  - the numbers.

  A different answer changes code, not only the document. Play him from the debug page: key 4
  → Zone 6 → Māra.
- **Zone 6 (v0.12.0), every call provisional** (`Zone6.gdd` §10): the twelve bosses; the
  defeat rule (25 % floor, unlimited retries —
  #65); every number (#66); the Frontier's core on Starland's sea-level plain until its own
  arena. Laws for the other seven realms (#62). Play both variants: the debug page (key 4 →
  Zone 6) forces a variant, stages any zone-6 boss, and sets gravity and seals.
- **Design gaps** (audit Part 2):
  - the ultimate does nothing for four of the five fighters (PumpKing's is built, v0.12.11);
  - every realm's boss is PumpKing (beating him recruits the realm's own since v0.12.9);
  - ~~8 of 14 items cannot be obtained~~ (v0.12.8: every item has a source);
  - ~~"?" nodes have 3 placeholder events~~ (20 since v0.12.8).
- **Two parallel sessions started 2026-11-27 from v0.12.7:** **`recruit-shelter`** (merged as
  v0.12.9) and **`pumpking-ult`** (merged as v0.12.11). Both were archived on 2026-11-28 on the
  owner's word; their branches stay as refs.
- **v0.12.9's calls for the owner to confirm** (written into the GDDs; each changes code if
  answered otherwise). **Confirmed 2026-11-28:** a recruit takes the first empty team slot; the
  interact keys (E, W / ↑). Still open:
  - a run starts with its home protagonist alone (Pomegraknight — every run's home is
    VanillaKindom today);
  - the recruit belongs to the realm, not the boss kit; homes VK Pomegraknight, KH PumpKing, TF
    Pixolotl, **SL Cleopastar** and **BM Sifu Pangda** (the last two provisional, TBD #37/#38);
    HollowCastle, TheDeserted and the Palace of LOOING recruit nobody (TBD #70);
  - a recruit joins at full HP, with the roster's shared Blessings;
  - one fighter: no Switch slot, Tab does nothing;
  - one room, 48 × 16 m, for every world until each has its own (TBD #71); a closed station
    stays, dimmed, and says why.
- **v0.12.11's calls for the owner to confirm** (in `PumpKing.gdd`'s decisions log).
  **Answered 2026-11-28 (v0.12.13):** the size (a slowed enemy walks out in exactly 4 s), items
  are silenced, a prisoner does not see the border (the whole view another world — for
  multiplayer, TBD #87), and each fighter's ring is their own and kept. **The size, 2026-11-28
  (v0.12.15):** the owner found the rule's 19.1 m too big and set **8 m**. Still open:
  - cast range 8 m;
  - silence shuts skills, not the basic attack (the seagull's poop is its basic attack);
  - ~~"one cell around you" = a 3 m sight cap~~ (gone with the realm, v0.12.21); the border is not a wall;
  - eight pumpkins a prison, 10–25 damage, no shove; the recast is free, once, after the
    warning, and its 100-damage blast does not shove (it would throw the prisoners out);
  - one prison at a time; it outlives a Tab switch and his death;
  - ~~BOSS PumpKing does not cast it yet~~ (he does since v0.12.19); ~~the realm view is drawn over
    the fight~~ (a sub-realm of its own since v0.12.21). Try it: debug page (key 4) → PumpKing →
    *Fill the ult ring (then Q)*.

## 5. How to work here (each of these cost hours)

- **Models on this Mac.** In the desktop app, subagent models `opus` / `sonnet` / `haiku`, the
  default subagent model, `WebSearch` and `WebFetch` are routed to DeepSeek and fail. Spawn agents
  with `model: "fable"`, or fork: a fork inherits the session's model, so an Opus session can still
  delegate. Read the web through the browser pane.
- **Budget.** Fable and the 5-hour window both ran out repeatedly.
  - Resume a stopped agent with `SendMessage`; do not start a new one.
  - Keep briefs targeted: name the files and caveat headings to read.
  - Commit in versioned pieces as each piece is verified.
  - Read `get_usage` before starting sessions in parallel: on 2026-11-29 the weekly Fable limit was at 71 % a day and a half into its week.
- **Reading.** Since v0.18.2 `KNOWLEDGE.md` is only the conventions core (19 KB): read it whole.
  Its caveats live in seventeen topic skills, `.claude/skills/fableland-*/` (listed at its end):
  open only those for your area (named per task above); a cited one is found by its version tag,
  `grep -rn 'v0.x.y' .claude/skills/`. `Migration.md` is 129 KB; do not read it whole.
- **Python:** `/opt/homebrew/bin/python3` only. The `python3` on the PATH is an x86 Anaconda that
  starts Godot under Rosetta and hangs loops.
- **Godot runs:** every run gets a scratch `HOME`, because `user://` is one folder shared with
  the owner's saves and editor maps.
- **Fresh worktrees:** a fresh worktree has no import cache; import first (KNOWLEDGE caveat).
- **Parallel branches:** have one integrator land them.
  - Each agent writes its changelog, caveats and TBDs to `Docs/_handoff/<name>.md`; only the integrator edits `Migration.md`, `KNOWLEDGE.md` and the version trio.
  - A branch that re-applied a base from a patch merges cleanly only with `git cherry-pick -n <base>..<tip>`.
  - A session whose branch was cut before a change of units or grid merges the line into its own branch first (`Tools/scale64/README.md` §2); the integrator's merge is then clean.
- **Units, and "nothing moved":** never type a pixel number in world code — `Units.Px` for metres, `Units.ViewPx` for design pixels. After a change of units, grid or map builder, capture before and after and compare the pixels (KNOWLEDGE v0.12.23): the suites assert what plays, not what is seen.
- **Images:** Tripo Studio web in the browser pane (memory note). The month's free images are
  94/100 used.
