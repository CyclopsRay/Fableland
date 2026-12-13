# Hand-off: the game's start, stories (difficulty), the ship, map-first saves, pointers, the BOSS look, the Practice icon

Branch `claude/game-start-difficulty-7c157d` (worktree `.claude/worktrees/game-start-difficulty-7c157d`),
fast-forwarded to local `main` v0.21.5 `926fa7a` before the first edit. **Version v0.22.0.** The commit that carries this note is v0.22.0 (until the owner says to commit, this
worktree's working tree holds it). Not merged into `main`, not pushed: both on the owner's word.

The first session hit its usage limit mid-wrap-up (2026-12-13) with everything built and one check
unfinished; the second (the same day, on the owner's "Yes, add it") added the Practice icon, finished the
checks, found and closed the gaps of §3 in review, and wrote the docs.

## 1. The owner's brief (2026-12-13, six points)

> In this version, we want to start with bug fixing, and improve the experience.
> 0. when a new game starts, the player can choose the land to embark. At this time all the lowest level are
> highlighted, you can choose one. Then, the ship will drift close to the designated point, and a new node will
> attach to it. We start from the ship. The ship is a shelter point where inside there is a chest in it, and you
> can choose 1 of 3 holding items. You can also change your build here (just like other shelter points), and
> enchant. Noted that we also want to do the difficulty challenge in the future, where the buffs will be less, and
> some difficulties will reduce the item choise, or doesn't allow you to enchant once at the beginning of the
> game, so don't hard code those options.
> 1. We haven't talk about the difficulty settings. Before picking the start realm, the line starts: "This is a
> story about" (friendship, adventure, tribulation, catastrophe, annihilation) (or other words). Let's just
> implement the friendship (as it is now) and adventure (that you don't have a choice to choose the starting
> item), tribulation (you don't get starting enchant). For the rest just keep them as tribulation for now. You can
> change for other better words, if you like. After this selection, is the starting realm selection. But also
> give a "left arrow" in the left bottom if the player wants to change the hard level.
> 2. When enter the game, always enter the map page first. If it is in the middle of a fight, don't save the
> result. This gives the players another chance to challenge a level (That is my mercy, you are welcome.)
> 3. In game, if the goal (wonder page, or other goals) is out of the screen, show a pointer to it at the edge.
> The BOSS also needs a pointer.
> 4. The BOSS's mugshot should be flipped to face left, and covered in a darker palette. Its color also should be
> darker. We'll apply a 着色器 later but just do so for now
> 5. where is our practice mode? I don't see the icon on the theme page. Maybe it is in another thread and we
> haven't merge it

On 5: practice mode is Testing (v0.13.4, merged), under DBG then TEST, with no icon by the owner's ruling of
2026-11-30 (`MainPage.gdd` brief 14). Asked whether to add a Practice icon on the title page that opens it, the
owner said **"Yes, add it"**.

## 2. What is built

| Point | What | Where it is written | Code |
|-------|------|---------------------|------|
| 1 | **Stories**: five; what each gives is numbers | `NODES.gdd` §11.1, T60 §2 | `Data/Balance/Shared/Story.json`, `Data/Balance/Stories/*.json`, `StoryNumbers`, `StoryTable`, `RunState.Story / ShipRules` |
| 1 | **The bubble's story step**, then the kingdom, with the arrow back | `MainPage.gdd` "Starting a new game" | `WorldPicker`, `SaveBook`, `PageWriting` |
| 0 | **The ship** on the map: at sea, the landings ringed, the mooring and its lane | `NODES.gdd` §11.2, `MapGDD.md` §6a | `MapGraph.AddShip / MoorShip / MooringOf`, `MapNode.IsShip`, `MapEdgeKind.SeaLane`, `RunState.Ship.cs`, `MapControllerLanding.cs`, `OverworldPageView` |
| 0 | **The ship's room**: gangway, sea chest, altar (free while the story allows), team board, lantern | `NODES.gdd` §11.3 | `ShelterKind.Ship`, `ShelterTable.Ship`, `ShelterStations`, `SeaChestPanel`, `EnchantPanel`, `RunState.TryTakeFromShipChest / EnchantIsFree` |
| 2 | **Map first; a save never holds a fight**; a fall cannot be quit out of | `NODES.gdd` §7.5 | `RunState.CheckpointBeforeFight`, `SaveAndQuit(fightUnfinished)`, `ResumeLoadedRun`, `WakeBeforeASavedFight`, `GameManager.SaveBattleAndQuit`, `PauseMenu` |
| 3 | **Pointers** to a goal off the screen, and to the boss | `HUD.gdd` §7 | `GoalMark`, `Mission.CollectGoalMarks` (five missions), `GameManager.PushGoalPointers`, `Hud.SetGoalPointers`, `GoalPointers` |
| 4 | **The BOSS's look**: face turned left and shaded; a realm boss's body shaded | `HUD.gdd` §3, `FOES.gdd` §8.2 | `BossLook`, `BossBar`, `BossSetup.ApplyRow`, `CharacterController.SetBaseTint` |
| 5 | **The Practice icon**; the screen titled PRACTICE | `MainPage.gdd` §5, `TestingMode.gdd` §5.1 | `Scenes/Menu.tscn`, `icon_practice.svg`, `MenuController.OpenPractice`, `TestingSetupController` |
| — | **Bugs fixed:** a function node's fall never flickered or warned; a shelter's room never warned | `NODES.gdd` §7.4, `MapGDD.md` §8 | `VoidSchedule.IsFunction / FunctionFalls / IsFlickering`, `RunState.GroundFallsTonight / VoidTonightWarning`, `ShelterController.Confirm` |

## 3. Found in review on the second day, and closed

1. **A shelter's lantern never gave the VOID's warning** (pre-existing for hubs; the ship's room has a lantern
   too). The first day's fix made hubs flicker and the map warn; indoors nothing warned. Now every door that ends
   a day asks with the run's rule.
2. **"Leave the fight" could take back a death**: for the 1.2 s between the fall and the run-over screen the
   pause menu still opened, and quitting an undecided fight writes nothing. The pause menu no longer opens then.
3. **The HUD check's fight section never ended** (the first day's "never reported"): it waited on a render
   signal a headless run never sends. It now waits on frames; and it gained the Black Prison step (a boss in
   another realm is not pointed at).
4. **The boss's face was drawn beside its pointer chip**, not in it (a mirrored rect placed wrongly). Every
   check was green; the picture showed it.
5. **The docs said every lane ashore was clear of pins and roads.** A scan of 600 maps said otherwise (§6);
   the docs now say what was measured, and a lane that would run over a pin makes the mooring look further
   along the coast (which halves those cases).
6. **A practice fight's pause menu read "Save & Quit"**, which it never did there: it reads "Back to the
   setup" now. The shelter's "[E]" prompt hides while a station's own screen is open (it went stale there).
7. Smaller: the wave mission counted its foes by building a list every frame; the pointers made arrays every
   frame. In the checks: the write before a fight could not be seen missing (the slot already held that
   state); the island's cache was looked at a scene too early; "no mark during the countdown" was asserted
   before a frame had passed; one loop never ended on a broken build. Each was found by a deliberate break
   the check let through (seven of 58), and mended.

## 4. Checks

- **Build:** `dotnet build Fableland.csproj`, 0 warnings, 0 errors.
- **All 31 headless checks green on the finished build** (2026-12-13, under a scratch `HOME`), run twice
  from the first to the last: GameStart 858 · Balance 293 (46 files) · Dictionary 2853 PASS · SaveBook 117 ·
  MainPage clean · Hud 360 · Testing 127 · Flow 100 · Zone6 115 · Realm 44 · RecruitShelter 424 · RunWalk 2077
  (7 worlds) · BossFight 761 (16 bosses) · Status 98 · Cleopastar 68 · PixolotlAnim 264 · PixolotlKit 75 ·
  Pome 27 · Audio 1272 · Feedback 248 · Vfx 1879 · Soul 72 · LavaTrap 71 · Liquid 42 · LiquidLab 52 ·
  ColliderStudio 27 · Foreground 532 · KhMaps 3391 · MapContent 5117 · ObjectEditor 111 · Obstacle 332.
- **New:** `res://Scenes/Run/GameStartCheck.tscn` (`40-QA.md`; `NODES.gdd` §11.5).
- **Grown:** `HudCheck` 124 → 360 (the boss's look; the pointers on a bare HUD and in a real fight against BOSS
  PumpKing, his Black Prison included; the face in its chip); `TestingCheck` 90 → 127 (a real fight of each
  other kind for the goal marks and their pointers; the practice pause menu); `MainPageCheck` (the Practice
  icon); `SaveBookCheck`, `FlowCheck`, `Zone6Check`, `RunWalkCheck` (the new start).
- **58 deliberate breaks, each caught**: GameStart 34, Hud 13, Testing 7, MainPage 3, SaveBook 1. Seven were
  let through at first and the checks mended (§3.7). The runner is not kept (it lived in the session's
  scratch folder); each break is one line, named in `40-QA.md`'s entries.
- **Seen once, not explained:** `BossFightCheck`'s "black prison walk-out" timed 1.02 s against 0.89 s in one
  run of five on this tree; green in the other four. It is PumpKing's code, which this work does not touch.
- **Measured, not checked:** the ship's lane over 600 maps (§6).
- **Pictures** of every new screen were taken on the finished build and sent to the owner (twenty); with
  `-- --shots=<dir>` in a window `GameStartCheck`, `HudCheck` and `TestingCheck` save them again, and
  `MainPageCheck -- --out=<dir>` the title page.

## 5. Decisions made for the owner to confirm or change

1. **Adventure = one item in the chest, not chosen** (`chestChoices` 1). "No starting item at all" is 0.
2. **Tribulation = adventure and no enchantment**; catastrophe and annihilation are tribulation for now, and the
   picker says "Not written yet: told as tribulation."
3. **The chest's pool is six items** (FanChen's Heart, Yukai's Rope, the Forgotten Kashaya, Pome's Bravery, DD,
   Pixolotl's Feather); the seed deals three, so the same run always shows the same chest.
4. **The very first game is asked its story too**, then starts in the Vanilla Kingdom.
5. **The ship's room opens by itself after the landing**; it has a lantern and no Blessing; the step ashore is
   a fight (the ship does not conquer its town).
6. **A fight quit undecided returns the run to before the step in** (place, stamina, HP), not to the fight's
   door; **a fall cannot be quit out of**.
7. **Only realm bosses' bodies are shaded** (zone 6's have their own looks); every boss's face is.
8. **Slaughter marks a wave's last three foes**; a whole wave is not marked.
9. **The stories' lines** are mine ("A gentle telling: the sea is kind to those who set out together." / "You
   take what the sea gives you." / "Nothing is given twice."); the five words are the owner's.
10. **The Practice screen** is the Testing setup as it is (plain lists and spin boxes), retitled; it shows every
    setting a fight reads, which is more than a player needs.

## 6. Not done

- No art: the ship, its room, the chest, the pointers' chips and the Practice icon are drawn in code or as a
  plain SVG (`// NOTE(art)`); the BOSS's shade waits for its shader.
- The harder stories have no rules of their own.
- **The ship's lane ashore is not always clean.** It never leaves its realm's land; measured over 600 maps
  (4,206 landings, `GameStartCheck -- --scan-moorings=120`) about 1 landing in 15 crosses a road and 9 run over
  another node's pin, because some level-1 towns have no clean way in from the sea. The cure is a lane with a
  bend, or leaving such a town unringed (the brief says every lowest-level town is highlighted).
- Not merged into `main` and not pushed: both wait for the owner's word.
