# Hand-off — `fix-hub`: what a shelter's stations do, and how they look

Branch `worktree-agent-aa14abcf4ad6531f3`, on top of `8acecdfd` (v0.22.8). No version bump (the lead lands it);
where a doc needs a version it has the date, 2026-12-14. The owner, 2026-12-14:

> 3. Changes for the trasnportation hub:
> a) If you have the stamina and if a function requires a stamina, it should have some visual effects telling you
> that use this function will cost your stamina, like a some stars and dusts circling it. If you don't have stamina
> or you already used it then the stars will gone and the function gone pale.
> b) The firecamp change the function to provide 3 fire spirits, each recovers 30% max HP (1/3 excess turns to max
> HP), the max HP is the original HP (so for pomo it will be 200*30% = 60, always), and you can assign them to the
> team (the active team build will be listed below), so when you use the campfire you automatically gain 3 fire
> spirits, and in the open window you need to allocate them to the team. It must be allocated right now or those
> spirits will be gone. The initial boat also should have the whetstone and the anvil. The normal transportation
> hub should also have a chance to have a chest (lets set to 50% for now).
> Plantation visual needs to change to real slots, horizontally aligned

Status: **see §9** (kept current; the last section says what is not done).

## 1. The five pieces

### 1.1 A station shows that it will cost stamina (a)

- A station whose use takes the day's stamina wears a **sign** while it can be used: a tilted ring of gold dust
  turning round the station, six four-pointed stars riding it faster, each brightening the dust in its wake; the
  ring's far half passes behind the station (`StationCostSign`, two canvas items: the far half shows behind its
  parent). With **no stamina**, or **once used**, the sign is gone and the station is drawn **pale**: its own
  picture drained to a chalky grey and half let go (`StationPale`, a `canvas_item` material; a tint can only darken,
  and dark is how a station closed for another reason is still drawn). Pale is closed, and the prompt says which:
  "This shelter's Blessing is spent." / "No stamina left today: this takes the day's stamina. Finish the day at
  the lantern and come back in the morning." / "The ship's one sharpening is used."
- One rule: `StationOffer.TakesStamina` (set by the station's behaviour for this kind of shelter). The sign is
  `ShowsCost` (open and taking), pale is `Pale` (closed and taking); `ShelterStationNode.Show` does both.
- Numbers: `blessing.staminaNeeded` 1 (`Shared/Story.json`). Presentation numbers, in code (T60 §1): 6 stars, 30
  dust motes at full particles, 8 at the lowest (`StationCostSign.DustFor`), one turn in 7 s, the dust at a third of
  that pace.
- Off screen it costs nothing: a `VisibleOnScreenEnabler2D` switches the sign's processing off, and only its own
  `_Process` asks for a redraw. (In today's rooms the three are never off screen: a room is 52 m, a screen 36 m.
  The windowed check lifts the campfire off the screen to prove it.)
- The reduced-effects setting: `FeedbackSettings.Particles` (0.25 – 1) thins the dust; the stars are information
  and stay, as that setting's own doc says of telegraphs.

### 1.2 The campfire gives three fire spirits (b)

*(The window of the first bullet was rebuilt the same day: each fighter is a button, a click gives a spirit at
once, no Give / Take back / Done. See §10. The rest of this section stands.)*

- Using the campfire asks as every Blessing ("…use all your stamina and the Blessing of this shelter…", with the
  VOID's warning on ground that falls tonight). On Yes the **fire's window** opens (`FireSpiritPanel`): the spirits
  above, in hand; the active team below, a card each (mugshot for the HP band it will have, "HP 120 / 150", a bar,
  the spirits it holds, what they will do: "+45 HP" or "+24 HP, +15 max HP"). **Give a spirit** / **Take back** on
  each card; **Done**. Nothing is given until Done. With spirits in hand Done first says "Two fire spirits are
  still in your hand. Leave the fire now and they are gone." and asks *Stay by the fire* / *Let them go*.
- Then: the spirits are given (`RunState.TryGiveFireSpirits`), the Blessing spent, the day ended; at an Eidolon
  Shelter the bridge is crossed first and the spirits given after (the crossing writes the run before a far fight:
  that save must hold neither the healing nor a Blessing unspent beside it).
- The rule (`RunState.FireSpiritsOn`, pure), in points of the fighter's ORIGINAL max HP (100; `CharacterTable.BaseHpOf`
  is the kind's `body.hp`): a spirit is `fireSpiritHealShare × 100` = 30; `excess = max(0, hp + n × 30 − max)`;
  `max += excess / fireSpiritExcessPerMaxHp`; with excess the fighter is left full at the new max. Order-free.
- Numbers (`Shared/Story.json`, `blessing`): `fireSpirits` 3, `fireSpiritHealShare` 0.3, `fireSpiritExcessPerMaxHp` 3.
  (`BlessingNumbers.Validate` refuses more than 6 spirits, the most the window lays out, and an
  `excessPerMaxHp` between 0 and 1, which would make more max HP than was healed.)
- The save: `ProtagonistSaveData.SpiritMaxHpPoints` (float, new, at the end of the class; absent = 0). It is its own
  pool because it is one fighter's (a recruit does not inherit it) and is not whole. `RunState.EffectiveMaxHpPoints`
  now returns a float (whole points + spirit points − a frail day), and `CharacterController.HydrateRun` takes one.
- `RunState.RestBlessing` is gone (its one other caller, `Zone6Check`, gives a fire's spirits instead).

### 1.3 The ship has a whetstone and an anvil

- Stations at 26 m and 31 m of the ship's room (now 40 m wide; the lantern moved to 35.5). Sharpen Weapon /
  Sharpen Armor give what a hub's do (`blessing.sharpenAtk` / `sharpenDef`, 10 and 10, to every fighter).
- The ship has no Blessing: it has **sharpenings of its own**. Numbers in the story's `ship` section:
  `sharpens` 1 (how many times in all the two stations may be used: one, of the weapon or of the armor) and
  `sharpenTakesTheDay` true (all the day's stamina, 1 at least, and the day ends, as a hub's Blessing; false: free,
  the day goes on, saved at once). All five stories have these today; a story's file takes them away with
  `"sharpens": 0` (the stations stand, cold, and say "A story about … leaves the ship's whetstone and anvil cold.";
  the picker's line then adds "; no sharpening aboard").
- `RunState.TryUseShipSharpening`, `ShipSharpensLeft`; the save: `ShipSaveData.SharpensUsed` (new, absent = 0).

### 1.4 A Transportation Hub may hold a chest

- `RunState.HubHasChest(nodeId)`: `Rng.Sub("hub:chest:" + nodeId).Chance(hub.chestShare)`: a stream of the hub's
  own, so no other draw moves. `hub.chestShare` 0.5. Measured: 575 of 1,191 hubs over 60 maps (48.3 %).
- What it holds: the sea chest's rules (`ship.chestChoices`, `ship.chestPicks`, `ship.chestPool`), dealt for this
  hub by the same stream after the draw that decided it. `RunState.ChestAt(nodeId)` serves the ship's and a hub's;
  `TryTakeFromChest` (in its hub only; to the lead's hand when empty, else the backpack; saved at once).
- The station (`hub_chest`, "Chest", at 31.5 m; the room is now 52 m wide) is built only where the behaviour's new
  `Stands` says so. Its screen is `SeaChestPanel`, titled CHEST. Drawn as the sea chest, bound in brass.
- The save: `MapSaveData.HubChests` (new; a list of `{ nodeId, taken }`; null when no chest is touched).

### 1.5 The plantation shows real slots, in a row

*(What stands under a slot in the panel, and its buttons' names, changed the same day: one line, the expected
harvest; `Plant_{defId}` in a row of seeds; a ripe slot is `Harvest{plot}`. See §10.)*

- In the room: a planter box for each plot, side by side (`ShelterStationNode.SlotRects`, 2.2 m squares). In the
  panel: one column for each (`PlotSlotView` 132 px, name, state, buttons), in an `HBoxContainer`.
- One painter for both (`PlotSlotPainter`, from a `PlotView`): empty = a hollow and a dashed seed outline with a
  plus; planted = the crop as tall as it has come (a stalk and cap; a stem with leaves) and a pip per day; ripe =
  fruit, a glow, a gold frame.
- The button names a check presses are unchanged (`Plant{plot}_{defId}`, `Harvest{plot}`, `Done`).

## 2. What each station costs (as found, and as it is now)

| Station | As found (v0.22.8) | Now |
|---------|--------------------|-----|
| Campfire / whetstone / anvil — hub, Last Shelter | the Blessing, all the day's stamina, the day; **usable with no stamina left** (`Exits`: `Blessings: blessed`) | the same cost; **needs `blessing.staminaNeeded` (1) stamina** |
| The same — Eidolon Shelter | the Blessing; no stamina; crosses, the day goes on | unchanged; wears no sign |
| Whetstone / anvil — the ship | not there | one of the ship's `sharpens` (1), all the day's stamina (1 at least), the day |
| Lantern | ends the day (what stamina is left goes with it); needs nothing | unchanged; no sign |
| Road / gangway | nothing; needs stamina > 0 at a hub, the Last Shelter, the ship (the map's step is what costs) | unchanged; no sign |
| Team board, plantation, sea chest | nothing | unchanged |
| A hub's chest | not there | nothing |
| Enchanting altar | the Blessing of Shieldon, or a free enchantment aboard | unchanged |

## 3. Pictures: provenance and spend

**Nothing was painted. $0.00 of the $0.30 OpenAI budget spent, no Rika credits, no other service.** Everything
new is drawn in code in the room's flat look: the sign (`StationCostSign`), the pale material (`StationPale`),
the fire spirit and the HP bar (`FireSpiritIcon`, `SpiritHpBar` in `FireSpiritPanel.cs`), the slots
(`PlotSlotPainter`), the brass chest (`ShelterStationNode.DrawSeaChest`). The fighters' faces on the fire's cards
are the existing mugshots, the chest's items the existing item icons. No `Assets/` file was added.

## 4. Files

New: `Scripts/Run/RunState.Shelter.cs`, `Scripts/Nodes/Shelter/{StationCostSign,StationPale,FireSpiritPanel,PlotSlot}.cs`,
`Scripts/Run/Dev/RecruitShelterCheck.Hub.cs` (each with its `.cs.uid`), this file.

Changed: `Data/Balance/Shared/Story.json`; `Scripts/Data/Numbers/Stories/StoryNumbers.cs`, `Scripts/Data/StoryTable.cs`,
`Scripts/Data/ShelterTable.cs`, `Scripts/Data/CharacterTable.cs`; `Scripts/Nodes/ShelterController.cs`,
`Scripts/Nodes/Shelter/{ShelterStations,ShelterStationNode,PlantationPanel,SeaChestPanel}.cs`;
`Scripts/Run/{RunState,RunState.Ship,RunState.Items,RunState.Sandbox,ProtagonistState,SaveGameService}.cs`;
`Scripts/Gameplay/Characters/CharacterController.cs` (one word: `HydrateRun`'s points are a float);
`Scripts/Run/Dev/{RecruitShelterCheck,GameStartCheck,FlowCheck,Zone6Check}.cs`;
`Docs/NODES.gdd` (§1.2, §3.1, §3.3, §5, §5.0, new §5.0a–c, §5.5, §10, §11.1, §11.3, §11.4, §11.5), `Docs/MapGDD.md`,
`Docs/Gameplay.gdd`, `Docs/TestingMode.gdd`, `Docs/ITEMS.gdd`, `Docs/Tech/T30-FEATURE-BLUEPRINTS.md`,
`Docs/Tech/T60-DATA-FILES.md`.

Not touched (as asked): `project.godot`, `VERSION`, `GameVersion.cs`, `Hud.tscn`, `Migration.md`, `HANDOFF.md`,
`CLAUDE.md`, `AGENTS.md`, `KNOWLEDGE.md`, `Docs/Instructions/*`, `.claude/skills/*`, `Scripts/Gameplay/World/`, the
volume code of `CharacterController` and `BaseFoe`, `GameManager` (not at all), `RunOverController`, the HUD.

For the merge: the save's three new fields are appended (`ProtagonistSaveData.SpiritMaxHpPoints`,
`ShipSaveData.SharpensUsed`, `MapSaveData.HubChests`, and a new class `HubChestSaveData`), and
`SaveGameService.RoundTripSelfTest` holds them (three lines there: the likeliest place to meet another agent's
save field); `RunState.cs` changed in three places (`RestBlessing` removed, one line each in `CopyToSave` and
`CopyFromSave`; `SaveShip` / `RestoreShip` in `RunState.Ship.cs` also carry the hubs' chests, so `HydrateSave` and
`BuildSaveData` are untouched); `Story.json` gained two sections after `ship` (`blessing`, `hub`) and two keys in
`ship`, and `StoryNumbers` two `required` sections: another agent's new story key will sit beside them. If the
merged `Story.json` has a key `StoryNumbers` does not, or the reverse, every story fails to load and
`BalanceCheck` and `GameStartCheck` say so by name. `ShelterController.Exits` has a fifth parameter with no
default: a caller added elsewhere will not compile until it says what a Blessing asks of stamina.

## 5. Checks and result lines

Run headless, one after another, on `49bec497` (the last commit that changes code; the one after it changes only
this file), each with `HOME` in the scratch folder, exit code 0 every time:

```
RecruitShelterCheck: OK (4996 checks)
GameStartCheck: OK (935 checks)
FlowCheck: OK (114 checks)
SaveBookCheck: OK (117 checks)
RunWalkCheck: OK (2077 checks, 7 worlds)
Zone6Check: OK (115 checks)
RealmCheck: OK (44 checks)
TestingCheck: OK (467 checks)
HudCheck: OK (360 checks)
MainPageCheck: clean
BalanceCheck: OK (327 checks, 52 files)
DictionaryCheck: 60 entries (5 protagonists, 16 bosses, 14 foes, 14 items, 11 realms); 3073 checks, 0 errors, 0 warnings — PASS
FeedbackCheck: OK (248 checks)
VfxCheck: OK (1879 checks)
AudioCheck: OK (1283 checks)
```

`RecruitShelterCheck` and `GameStartCheck` were also run in a window with `-- --shots=<dir>` (there the sign's
clock is watched on and off the screen, three checks more): `RecruitShelterCheck: OK (4999 checks)` on `f4175482`,
`GameStartCheck: OK (935 checks)` on the tree that became `89393349`. The pictures are from those two runs; nothing
committed after them changes what a picture shows (`49bec497` changes a sentence for a fire of one spirit and a
bound).

One commit of the branch does not build: `76807a6e` (a name declared twice in the check; `cacdbb9c`, the next,
fixes it). Merge the tip, and do not bisect through it.
Before this work: `RecruitShelterCheck` 424 checks, `GameStartCheck` 858, `FlowCheck` 114 (now 114 of other lines:
its exits rule is stated for every stamina).

What they now hold (the text of a QA-manual entry is in §8a):

- **`RecruitShelterCheck`** — the fire spirits' rule (`CheckFireSpiritRules`), a hub's chest's rule over 60 maps
  (`CheckHubChests`), and in the real room: the cost sign with stamina, without, and with the Blessing spent
  (`TheCostSign`, `ExpectCostSigns`); the fire's window with a team of three, the warning, Done, the save and the
  next fight's body, and a fire left with spirits in hand (`TheFireSpirits`); an Eidolon Shelter's fire in front
  of a far fight (`TheFireAtTheBridge`); a hub with a chest and one without (`AHubsChest`); the plantation's slots
  in the room and in the panel, empty, half grown, ripe (`TendThePlantation`).
- **`GameStartCheck`** — the ship's seven stations; its sharpening by story (`CheckTheShipsSharpening`); a
  story's file patched in memory changing every shelter number with no code (`CheckAStoryChangesTheNumbers`);
  the save's `SharpensUsed`; the whetstone walked: pale with no stamina, signed with it, used, both cold after
  (`TheShipsWhetstone`).
- **`FlowCheck`** — the exits rule for every stamina: a hub's Blessing from `blessing.staminaNeeded` up, Finish
  the Day always, an Eidolon Shelter's crossing at any stamina.

## 6. Deliberate breaks

*(#4 and #5 broke the first fire's window, which is gone; §10.5's r3, r4 and r9 hold what they held.)*

Each: one line broken, rebuilt, the check run, the file put back with `git checkout` (which makes the next build
compile it again), and at the end a clean build and the full run of §5. Every one failed with a line that names
the rule (the first is quoted). Nineteen breaks in twenty runs (#8 against two checks); the lead asked for the
five to seven that matter most: they are marked **\***.

| # | The break | The check's line |
|---|-----------|------------------|
| 1 **\*** | a spirit heals a share of the GROWN max HP (`heal = … × max`) | `spirits: on a fighter grown to 150 points a spirit heals 45 points; it heals the share of the ORIGINAL max HP, 30 ("so for pomo it will be 200*30% = 60, always")` |
| 2 **\*** | no excess becomes max HP (`grown = 0`) | `spirits: a spirit on a full fighter is 30 of excess and grows max HP by 0 points; the file says 10 (one for every 3)` |
| 3 **\*** | the grown max HP is not written to the save | `spirits: loaded, Pixolotl's and Cleopastar's grown max HP is 0 and 0; the run's save keeps it (20, 8.3333)` |
| 4 **\*** | Done never says that spirits are in hand | `fire VK-H-1: Done with two spirits in hand must say they will be gone, and ask, before anything else (the fire let the player leave without a word: day 1 → 2, the Blessing spent)` |
| 5 **\*** | spirits left in hand go to the first fighter | `fire VK-H-2 (left with spirits in hand): one spirit was given to Pixolotl (50%) and two let go; the two must be gone, to nobody (Pomegraknight +20, Cleopastar +0)` |
| 6 **\*** | the sign is worn whenever a station takes stamina (`ShowsCost => TakesStamina`) | `stations: Hub blessed=True cross=False stamina=0: the campfire takes stamina: True, shows its cost: True, is pale: True; …` (27 lines) |
| 7 | the room's node wears it though the offer does not | `spent hub VK-H-1: the campfire wears the sign: True, is pale: True, takes stamina: True; with the Blessing spent and stamina in hand it is sign False, pale True` |
| 8 | a Blessing needs no stamina (`Exits`) | `stations: Hub blessed=True cross=False stamina=0: with its Blessing and no stamina the campfire must be closed for want of stamina ('')` — and in `FlowCheck`: `shelter: a blessed hub at stamina 0 offers Finish True, Back False, its Blessing True; a Blessing asks for 1` |
| 9 | a pale station is not given the pale material | `spent hub VK-H-1: the campfire is not drawn with the pale material` |
| 10 **\*** | the chance is 0.8, not the file's | `chests: 942 of 1191 hubs hold a chest (79.1%); the file says 50% (within 5.8% over that many)` |
| 11 **\*** | the stream is not named by the hub (`Rng.Sub("hub:chest")`) | `chests: in 0 of 60 runs some hubs hold a chest and some do not; the draw is each hub's, not the run's` (and 571 lines `… its own stream (seed:hub:chest:VK-H-1) says True`) |
| 12 **\*** | the chests taken from are not saved | `chests: loaded, the chests of VK-H-1 and VK-H-2 must stay opened (0 and 0 taken; )` |
| 13 | a chest gives a second item | `chests: a second item came out of VK-H-1's chest (''); the story allows 1` |
| 14 **\*** | the ship's sharpening is never used up | `sharpening (friendship): the ship gave 8 sharpening(s); the story gives 1 in all, between the whetstone and the anvil` |
| 15 | the ship's room has no anvil | `ship's room: built [gangway, sea_chest, enchanting_altar, team_board, whetstone, lantern]; the ship has the gangway, the sea chest, the altar, the team board, the whetstone, the anvil and the lantern` |
| 16 | the ship's sharpening is free whatever its story says | `ship's whetstone: confirmed, every fighter's ATK must be +10, the ship's sharpening used and the day over (day 1, 1 used, ATK [10, 10])` |
| 17 **\*** | the room's slots are stacked | `plantation VK-H-1: slot 2 ((-70.4, -281.6), (140.8, 140.8)) is not to the right of slot 1 ((-70.4, -140.8), (140.8, 140.8)): the slots stand in a row` |
| 18 | the panel's slots are stacked (a `VBoxContainer`) | `plantation VK-H-1: the panel's slot 2 ((510, 489), (132, 132)) is not to the right of slot 1 ((510, 223), (132, 132)): the slots stand in a row` |
| 19 **\*** | an Eidolon Shelter's fire heals before it crosses | `bridge fire TR-VK-1-1-KH-1-1-S: the save written before the far fight holds HP 100% and +13.33 with the Blessing unspent; it must be the run from before the fire …` |

Two mutants taught the checks something (§8): #4 first died of a throw, not of its line, and #18's first form
(`Vertical = true` on an `HBoxContainer`) changed nothing and survived.

The nineteen were run before the last small changes (the room's slots 1.9 → 2.2 m, the check's mouse clicks, a
bound in the file's validation). #1, #4 and #17 were run again on the final code and fail with the same lines
(#17's above is from that run); after them the code was put back, rebuilt, and the three checks run green again.

## 7. My choices, for the owner (each is marked "(mine; the owner's to change)" in `NODES.gdd`)

1. **A Blessing now needs 1 stamina** (`blessing.staminaNeeded`). "If you don't have stamina … the function gone
   pale" is read as closed: a pale station that still worked would be a trap. Before, a hub's Blessing could be
   used with none left (a player arriving on the last point, or sent back to a hub by a lost fight). Now such a
   player finishes the day at the lantern and uses it in the morning. `0` in the file is the old rule.
2. **Which stations wear the sign**: the Blessing's three at a hub and the Last Shelter, the ship's two. Not an
   Eidolon Shelter's three (its Blessing takes no stamina), not the lantern or the road (they take nothing
   themselves).
3. **The fire's window**: ~~Take back, and nothing given until Done~~ (gone in the revision, §10.9); the fighter is left full at the new max HP;
   any fighter of the active team, not the bench; **the max HP is that fighter's alone** (Rest's was everyone's).
4. **The ship's sharpening**: one, between the whetstone and the anvil, at a Blessing's cost (the day), in every
   story so far.
5. **A hub's chest**: the sea chest's pool of six, nothing left out for what the run owns (two of an item can
   happen); one chance for every hub, no promise per realm; nothing on the map says which hubs hold one; a run
   saved before the chests finds them shut where its seed puts them.
6. **Rooms grew**: a hub's 48 → 52 m (the chest's spot at 31.5; the plantation, the altar and the wanderer's spot
   moved right), the ship's 30 → 40 m.
7. **The numbers' home**: `Shared/Story.json` (so a harder story changes them with no code), not a file of their
   own.

## 8. Caveats (symptom, rule, why) — for the lead to file in the topic skills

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
- **`SceneIs<ShelterController>` answers with the room being left** (`fableland-headless-checks`, timing). A
  scene swap is deferred: a second `BeginAdventure` into a shelter from inside a shelter is answered by the old
  room for a frame. Go by the map between two visits (`BackToTheMap`), as the arena helper waits for an arena
  that is not the last one.
- **What a step gives comes after the save the step writes** (`fableland-run-saves`, run flow; designed around).
  An Eidolon Shelter's crossing writes the run before a fight on the far shore, with the Blessing unspent. Had
  the fire's spirits been given before the crossing, that save would have held the healing AND a fire still to
  use: quit the fight, wake healed, light it again, for ever. Rule: anything a day-ending or crossing action
  grants is applied after `CheckpointBeforeFight` has written (the old Rest was applied after, and so are the
  spirits); `TheFireAtTheBridge` holds it and mutant #19 fails it. Why: v0.22.0's "the write before a fight comes
  before the step changes anything" has a second half: nothing the step gives may come before it either.
- **Nothing is on screen in a headless run, so a `VisibleOnScreenEnabler2D` never enables** (`fableland-headless-checks`,
  timing; `fableland-feedback-vfx-audio`). The cost sign's clock stays at 0 headless: a headless check asserts
  the sign's state (worn, pale, its dust for a setting), never its motion. And today's rooms are less than two
  screens wide, so no walk takes a station off the screen: the windowed check lifts the campfire 200 m up to see
  the sign stop, and puts it back.
- **A status line that wraps runs under the prompt box** (`fableland-hud-ui`; found in the first capture of the
  ship). The ship's status says three things and is two lines at 1152 px; the prompt box started at a fixed
  96 px. Rule: place what stands under a wrapping `Label` by its `GetLineCount()` (it shapes the text at once).
- **A panel that gains a line can leave the screen** (`fableland-hud-ui`; found in captures). The plantation's
  panel with a three-line hint, and the fire's window with its warning, ran past the foot of a 648 px screen. A
  station's panel starts at 172 px (under the prompt) and has 476 px; the prompt is put away while a panel is
  up, so a tall one may start where the prompt stood (the fire's at 92, the plantation's at 104), and a line
  that appears takes another's place (the warning stands where the news line stood). `TheFireSpirits` asserts
  the window is inside the screen.
- **A number that stops being whole: widen the reader, keep the int where a sheet holds one**
  (`fableland-numbers-dictionary` / `fableland-run-saves`). `EffectiveMaxHpPoints` became a float (a third of an
  overflow is rarely whole); `HydrateRun` takes a float; every caller compiled unchanged. The Testing sheet
  (`TestFighter.MaxHpPoints`) holds whole points, so a fight remembered from a run rounds what its spirits grew.
- **A story's rule is proved by patching its file in memory** (`fableland-numbers-dictionary`). `Balance.ReadText`
  can be wrapped and `Balance.Forget()` called: `CheckAStoryChangesTheNumbers` writes a story's file as a designer
  would and holds the game to follow it. Put both back in `finally`, and assert the files' own numbers are read
  again afterwards.

### 8a. The text of a QA-manual entry (`Docs/Instructions/40-QA.md` §2 is the lead's to edit)

*(§10.8 changes three of its sentences, its counts and its pictures' names.)*

> **The recruit and shelter check — also the hub's rules (2026-12-14).**
> `Godot --headless --path . res://Scenes/Run/RecruitShelterCheck.tscn` (exit 0 = clean; about 30 s; 4,996 checks).
> Run it after touching a shelter's stations or room (`ShelterTable`, `ShelterStations`, `ShelterStationNode`,
> `ShelterController`), the sign of a stamina cost or the pale look (`StationCostSign`, `StationPale`), the
> campfire's fire spirits (`RunState.FireSpiritsOn`, `TryGiveFireSpirits`, `FireSpiritPanel`), a hub's chest
> (`HubHasChest`, `ChestAt`, `SeaChestPanel`), the plantation's slots (`PlotSlotPainter`, `PlantationPanel`), or a
> shelter number in `Shared/Story.json` (`blessing`, `hub`). Besides recruitment and the room as before, it holds:
> the three stations of the Blessing wear the sign while it and the stamina it asks for are there, are pale with
> no stamina or once used, and no other station wears either (an Eidolon Shelter's take no stamina and wear
> none); the dust thins with the particles setting and the stars do not; a fire spirit heals the file's share of
> a fighter's ORIGINAL max HP, the file's part of the excess becomes that fighter's max HP and is saved, any
> order gives the same, only the team can be given one, and a save from before loads; the fire's window lists
> the team under the spirits, shows a split before it is made, gives nothing until Done, says so before the
> player leaves with spirits in hand, and those are gone; an Eidolon Shelter's fire crosses before it heals;
> half the hubs hold a chest (measured over 60 maps, within four standard errors of the file's share), the same
> for the same seed, each on its own stream, by the sea chest's rules, and a chest taken from stays opened
> through a load; the plantation's slots stand in a row, in the room and in its panel, and show empty, half
> grown and ripe. In a window with `-- --shots=<dir>` it also watches the sign turn on screen and stop off it,
> and saves the pictures (`hub-signed`, `hub-pale`, `fire-before`, `fire-after`, `fire-warning`,
> `hub-chest-room`, `hub-chest-open`, `hub-plantation-room-empty`, `hub-plantation-room-growing`,
> `hub-plantation-empty`, `hub-plantation-growing`, `hub-plantation-ripe`).
>
> **The start check — also the ship's whetstone and anvil.** `res://Scenes/Run/GameStartCheck.tscn` (935 checks)
> now holds the ship's seven stations, its sharpening by story (how many, aboard only, the stamina it takes), the
> whetstone walked (pale with no stamina, signed with it, confirmed: +ATK to every fighter, the day over, saved,
> both stations cold after), and that a story's file alone takes the sharpening away, makes it free, changes the
> fire's spirits, what a Blessing asks of stamina and how many hubs hold a chest. Run it too after touching a
> story's file or `StoryNumbers`. Pictures: `start_ship_room`, `start_ship_whetstone`, `start_ship_used`.
>
> **The flow check** holds the exits rule for every stamina (`ShelterController.Exits`).

And for `CLAUDE.md`'s list of checks (the lead's to edit): "for a shelter's stations or room, the sign of a
stamina cost, the campfire's fire spirits, a hub's chest or the plantation's slots also the recruit and shelter
check, `res://Scenes/Run/RecruitShelterCheck.tscn`"; the start check's line gains "the ship's whetstone and anvil,
a story's shelter numbers (`blessing`, `hub`)".

## 9. Status, and what is not done

**Done**: the five pieces, their numbers in data, the save, the three checks extended, the other twelve run, the
nineteen breaks, the pictures, the docs.

Pictures (windowed, 1152 × 648), in `/private/tmp/claude-501/s/183330868486/scratchpad/agents3/hub/shots/`:
`1_hub_signed.png`, `2_hub_pale_no_stamina.png`, `2b_hub_pale_blessing_used.png`, `3_fire_spirits_before.png`,
`4_fire_spirits_after.png`, `4b_fire_spirits_warning.png`, `5_ship_room.png`, `5b_ship_whetstone.png`,
`5c_ship_sharpening_used.png`, `6_hub_with_chest.png`, `6b_hub_chest_open.png`, `7_plantation_room_empty.png`,
`7b_plantation_room_planted.png`, `8_plantation_panel_empty.png`, `8b_plantation_panel_planted.png`,
`8c_plantation_panel_ripe.png` (the raw sets are in `r3/` and `g3/` beside them).

**Not done, or not verified**:

- **Nothing was painted** (no need was found; the budget is untouched). The fire spirit, the slots and the sign
  are code drawings in the room's placeholder look, each marked `TODO(art)`; they will want the room's art when
  the room gets its own.
- **The dictionary has no entry to change**: no entry names Rest or the campfire (`DictionaryCheck` is clean).
- **The picker's line** (the save book's bubble) names the ship's sharpening only where a story takes it away or
  gives it for nothing; today no story does, so the bubble reads as before.
- **The map does not say which hubs hold a chest** (a choice, §7).
- **The fire's and the chest's panels are mouse-driven**, as every shelter panel is (their buttons take no
  keyboard focus); the room itself is walked with the keys.
- **Played by hand: no.** Everything above is from the checks and from captures of the checks' own walks; nobody
  has sat down and played a day through a hub with the mouse.
- **Other window shapes**: the captures are 1152 × 648. The sign's culling was proved by lifting the station
  off the screen, not by a narrower window.
- **`KNOWLEDGE.md`, `CLAUDE.md`, `40-QA.md`, `HANDOFF.md` and the topic skills are the lead's**: §8 and §8a hold
  what should go into them. `KNOWLEDGE.md`'s line on ATK and DEF still holds (the 10s are now the story's
  `blessing.sharpenAtk` / `sharpenDef`); its "permanently increased via shelter Blessings" is true of ATK and DEF,
  and max HP is now the fire spirits'.

## 10. Revision of 2026-12-14

The owner saw the pictures of §9 and asked, the same day, for three changes to the windows:

> 2. the current description in the menu is too much. We had that "question mark" by the title design so when the
> cursor hover over the questionmark the explaination pops out. For fire spirits, we can further simplify the
> window, each protagonist is a button and when the cursor move over it and click, the spirit is used up. You
> wouldn't think that the player needs to overthink in healing which protagonist and even regret, right?
> 3. For plantation below the slot is the "expected harvest" and if the outcome is random just place "random" below

First the branch was brought up to the lead's: `git merge b9d83415` (v0.22.10; the merge commit `666c25f6` has the
lead's tree exactly), `--import`, a build (0 errors, 0 warnings). No version bump here either. The revision's
commits (the top of `git log --oneline b9d83415..HEAD`):

```
3d676ced fix(hub): the room's planter boxes follow the plantation's panel at once; six spirits on one fighter stay on its button; the hand-off's section on the revision (results still to fill)
43a9130c fix(hub): the docs of the revision — NODES §5.0c, §5.0d, §5.5 with the owner's words and my choices; the closing beat's timer is guarded
b5b0778f fix(hub): a light edge on the fire's way out and on a seed's button, so each reads as something to press
516807c5 fix(hub): a question mark by every window's title, a fighter is a button at the fire, the expected harvest under each slot
666c25f6 Merge commit 'b9d83415' into worktree-agent-aa14abcf4ad6531f3
```

and one more after them, which only fills in this section's result lines. (That command also lists the eleven
commits of §1 to §9, `7367275e` … `730e0276`: the lead's `b9d83415` holds their work as one commit, not as
ancestors. `git diff b9d83415 HEAD` is the revision alone.)

**What this section replaces above**: §1.2's window (Give / Take back / Done, the warning, Stay / Let go), §1.5's
column under a slot and its buttons' names, §7's choice 3 where it says Take back and nothing given until Done,
§8a's sentences on the fire's window and the plantation, and breaks #4 and #5 of §6 (they broke a window that is
gone: r3, r4 and r9 below take their place). The rule, the numbers, the save, the sign, the chest and the ship
are as §1 to §4 say.

### 10.1 The three revisions

1. **A question mark by the title instead of a paragraph.** `HelpMark` (`Scripts/UI/HelpMark.cs`, new): a round
   "?" beside a window's title. While the cursor is over it the window's explanation is out, in a bubble under
   the mark; when the cursor leaves it is gone. One pattern: a window builds its title with
   `ShelterPanels.TitleRow(title, explanation)` and has it (`ShelterPanels.HelpOf(window)` finds it). The design
   that existed was Team Build's "?" (a button with an engine tooltip in `ShelterController.BuildTeamBuildPanel`),
   the only one in the game; it is this mark now.
2. **Fire spirits: a fighter is a button.** `FireSpiritPanel` is rebuilt: the spirits in a row, and under them one
   button for each fighter of the active team (its face, its name, "HP 75 / 150", a bar). The cursor over one
   lights it (a gold edge, a warm fill, the bar's preview brighter). A click gives it one spirit at once: the
   spirit leaves the row (a faint ring stays where it stood), a small one lands on the button, the HP and the
   face change. No Give, no Take back, no Done, nothing to confirm. What the next spirit would do is on the
   button without reading: a pale stretch of the bar (the healing, and past the bar's old end, after a tick, the
   max HP it would add) and one light line, "+45 HP" or "+24 HP · +15 max". The last spirit closes the window by
   itself, 0.7 s later.
3. **Plantation: under each slot, the expected harvest.** A plot's column is its slot and one line: "4× A Weird
   Mushroom", from the day it is planted to the day it is gathered; the one word "random" where the harvest is
   drawn at harvest; "empty" under a slot that holds nothing (mine). Nothing else stands under a slot. How far
   along is in the slot's picture (the plant's height, a pip a day); a ripe slot glows, wears "Harvest" across
   its top and is itself the thing to click; seeds are planted from one row under the slots (a button for each
   kind in the backpack, and under it what it would give), into the first empty slot.
   `ItemLedger.ExpectedHarvest(defId)` writes the line, `ItemLedger.RandomHarvests` says which crops are random.

**"random" is under no slot of the game today.** All three harvests are fixed in the code (a Rotten Mushroom
4× A Weird Mushroom, Pixolotl's Wish 2× Pixolotl's Feather, Pome's Seed 2× Pome's Bravery), so every slot names
its fruit. The word, the rule and the check are there: a crop's id in `RandomHarvests` makes its slot and its
seed say "random". The picture of it (`11_…`) and the check's line use Pixolotl's Wish **marked random for that
walk only** and put back. Which crop the owner means by a random outcome is a question for them (§10.9).

### 10.2 Which windows got the "?"

All five windows of a shelter's room (its confirmations are questions, not windows):

| Window | Built in | It had | Its "?" says |
|--------|----------|--------|--------------|
| **Team Build** | `ShelterController.BuildTeamBuildPanel` | a "?" with an engine tooltip | the same words, without their "Team Build" heading |
| **Fire spirits** | `FireSpiritPanel` | a paragraph under the title | from the story's numbers (`FireSpiritPanel.Explanation`): "The fire gives you three fire spirits. Click a fighter to give it one: a spirit heals 30% of that fighter's own max HP, at once. Healing past full is not lost: a third of it becomes max HP, for the rest of the run. A spirit you do not give is gone when you leave the fire." |
| **Plantation** | `PlantationPanel` | a paragraph under the title | "Put a seed from the backpack into an empty slot; each day's end grows it. Under a slot stands what it will give. Click a ripe slot to harvest it. Pome's Seed, Pixolotl's Wish or A Rotten Mushroom grows here. If the VOID eats this hub, its slots go with it." (the crops' names are read from `ItemLedger.Harvests`) |
| **Chest**, **Sea chest** | `SeaChestPanel` | a line under the title | what the story lets the player take and where it goes: "A story about friendship: take one of these. It goes to your lead's hand if it is empty, else to the backpack." |
| **Enchanting altar** | `EnchantPanel` | a paragraph under the title | what an enchantment costs here (the Blessing of Shieldon, or the ship's own) and what it does |

What a window still says itself is what the player is choosing between and what just happened: a chest's items
say what they are, the altar's where they lie, a fighter's button its HP; one short line of news after an action.
The check holds every window to it: no line of a window's own runs past 90 characters or repeats its mark.

**Not changed, and maybe meant too**: the room's own prompt for the station in reach ("[E] Campfire: Call three
fire spirits for your team — each heals 30% of a fighter's own max HP · uses the Blessing and ends the day") and
the confirmations. They are not windows, and the prompt is the one thing that says what a station does before it
is used. If "too much" was meant of the prompt as well, that is a small separate change.

### 10.3 Leaving the fire early, and the save

**One small button at the window's foot, apart from the fighters, whose face is its price**: "Leave the fire:
2 spirits will be gone" (the count is live; "1 spirit will be gone"). A click leaves. Nothing more is asked; the
spirits not given are gone, to nobody; the Blessing is spent and the day ends (or the bridge is crossed) exactly
as after the last spirit. The window's "?" says the same. The button is not there once nothing is left to lose.
There is no other way out of the window (no Esc, no click outside): the fire has been used.

**The save rule, now that each click gives at once.** A click is final in the window at once; **the run's own
record takes the spirits as the window closes**. `FireSpiritPanel` keeps what it gave and hands it over once, and
`ShelterController` does with it what it did before: a hub gives, spends the Blessing and ends the day in one
breath; an Eidolon Shelter crosses first (the crossing writes the run before a far fight) and gives after. The
player sees no difference (the room behind the window is left the moment it closes), and no save can hold a
healing beside a Blessing still to use. Nothing is saved while the window is open, as before: a game closed there
wakes before the fire was used. Break r9 writes each click to the run at once and fails the bridge's check and the
hub's; r10 gives before the crossing and fails the bridge's.

### 10.4 Checks and result lines

Run headless, one after another, each with `HOME` in the scratch folder, on `3d676ced` (the last commit that
changes code; what follows it changes only this file):

```
RecruitShelterCheck: OK (5095 checks)
GameStartCheck: OK (942 checks)
FlowCheck: OK (115 checks)
SaveBookCheck: OK (117 checks)
HudCheck: OK (360 checks)
MainPageCheck: clean
TestingCheck: OK (467 checks)
BalanceCheck: OK (332 checks, 53 files)
DictionaryCheck: 60 entries (5 protagonists, 16 bosses, 14 foes, 14 items, 11 realms); 3073 checks, 0 errors, 0 warnings — PASS
RunWalkCheck: OK (2077 checks, 7 worlds)
```

`RecruitShelterCheck` was also run in a window with `-- --shots=<dir>` on the same code: `RecruitShelterCheck: OK (5098 checks)`
(three checks more there, as in §5: the sign's clock on and off the screen). Exit code 0 every time. Before the
revision this branch had `RecruitShelterCheck` 4,996 and `GameStartCheck` 935 (§5). `FlowCheck`'s 115 (114 in §5)
and `BalanceCheck`'s 332 checks over 53 files (327 over 52) came with the lead's tree in the merge: the revision
touches neither check, nor any numeric file.

**One thing seen once, not mine to explain.** `RunWalkCheck` was run three times on the revision's code and ended
`OK (2077 checks, 7 worlds)`, exit 0, each time. In the first of the three its log held one engine exception,
`System.InvalidOperationException: Handle is not initialized` in `ScriptManagerBridge.SwapGCHandleForType`, under
`SceneTree.ChangeSceneToFile` called from the check's own `Enter` into a fight (`RunState.BeginAdventure`); the
glue logged it and the walk went on. The two later runs are clean, none of the forty-odd earlier logs of this
branch has it, and that check opens none of the windows changed here. It looks like the engine's own race between
the collector and a scene swap; I could not make it come back.

What changed in the checks:

- **`RecruitShelterCheck`** — `TheFireSpirits` is rewritten for the new window: the window's buttons are one for
  each fighter, `Leave` and `Help`, and no other; the cursor over a fighter lights it and gives nothing; a click
  (a real one: mouse motion, press, release at the button's centre) gives that fighter one spirit at once, and
  only it, and only one; a click on the title, on the spirits' row or on the "?" gives and takes nothing; the
  way out names what it costs; nothing is spent or saved while the window is open; the last click closes the
  window by itself, the day ends, the Blessing is spent, the save and the next fight's body hold what grew; a
  second fire is left after one spirit and the two left go to nobody. `TheFireAtTheBridge` clicks three times
  and holds the crossing's save to the run from before the fire. `ExpectHelp` (new) is run on the fire's window,
  the plantation's, a hub's chest, the altar and Team Build: a "?" beside the title, its explanation out only
  while the cursor is over it, on the screen, and no paragraph in the window. `TendThePlantation` holds one line
  under each slot and nothing else (`ExpectOneLineUnderEachSlot`): "empty", then the expected harvest from sowing
  to ripe, "random" under a crop made random for the walk; a seed is planted from the row; a ripe slot is
  gathered by a click on it; the room's planter boxes behind the open panel show what its slots show.
  `TheMostFireSpirits` (new) patches the story's file in memory to the most spirits a file may give (6): all
  stand in the row inside the window, and all six clicked onto one fighter stay on its button (a small spirit
  each up to three, then one and "×5").
- **`GameStartCheck`** — the ship's sea chest and altar: the "?" beside the title, out only under the cursor; the
  fire's explanation follows a story's numbers (`FireSpiritPanel.Explanation`).

### 10.5 Deliberate breaks

Twelve, each one line, rebuilt, `RecruitShelterCheck` run, the file put back; then a clean build (0 errors, 0
warnings) and the run of §10.4. Every one failed by name (the first line of each). The five that matter most are
r1, r3, r4, r5 and r9; r11 and r12 hold the two rules added last.

| # | The break | The check's line |
|---|-----------|------------------|
| r1 | a click gives two spirits | `fire VK-H-1: a click on Pixolotl must give him one spirit at once, and only him, and only one (0/2/0 given, 1 to give, 1 standing; his button says 'HP 155 / 155')` |
| r2 | the cursor over a fighter gives a spirit | `fire VK-H-1: with the cursor over Pixolotl his button must be lit and nothing given (lit True, 2 to give)` |
| r3 | the last spirit does not close the window | `fire VK-H-1: the last spirit given must close the window by itself, end the day and spend the Blessing (day 1 → 1, blessed True, scene Shelter)` |
| r4 | leaving gives the spirits left to the first fighter | `fire VK-H-2 (left with spirits to give): one spirit was given to Pixolotl (50%) and the fire left; the two not given must be gone, to nobody (Pomegraknight +20, Cleopastar +0)` |
| r5 | the "?"'s explanation stays out when the cursor leaves | `fire VK-H-1: with the cursor off the "?" the explanation must be gone (out: True)` — and the same line for Team Build, the chest, the plantation and the altar |
| r6 | the plantation's paragraph is back under its title | `plantation VK-H-1: the window carries a paragraph ('Put a seed from the backpack into an empty slot; …', 256 characters); what it explains is its "?"'s to say` |
| r7 | a crop marked random names a fruit | `plantation VK-H-1: under the slot of a crop with a random harvest stands '2× Pixolotl's Feather' (it is 'random'), and under the mushroom's '4× A Weird Mushroom'` |
| r8 | the days left are written under the slot | `plantation VK-H-1: half grown, under the slot still stands its expected harvest and no count of days ('4× A Weird Mushroom in 2 days')` |
| r9 | each click is written to the run at once | `bridge fire TR-VK-1-1-KH-1-1-S: the first spirit given must show on the fighter's button and leave the run's record for the crossing (1 given; the record at 80%)` — and the save's line of r10, and the hub's amounts doubled |
| r10 | an Eidolon Shelter's fire gives before it crosses | `bridge fire TR-VK-1-1-KH-1-1-S: the save written before the far fight holds HP 100% and +13.33 with the Blessing unspent; it must be the run from before the fire (half HP, nothing grown, the Blessing unspent), or a fight quit there wakes healed with the fire still to use` |
| r11 | a button shows a small spirit for every one it has taken, however many | `most spirits VK-H-1: with 4 of 6 given to one fighter its button must show one small spirit and '×4', inside the button (4 given; marks 4 at (480, 340), (104, 34), count '', …)` |
| r12 | the room's planter boxes wait for the panel to close | `plantation VK-H-1: with the panel still open the room's first planter box must show the Rotten Mushroom just planted (PlotView { DefId = , … Empty = True …})` |

### 10.6 Pictures

Windowed, 1152 × 648, from the check's own walk, in
`/private/tmp/claude-501/s/183330868486/scratchpad/agents3/hub/shots/` (new names; the sixteen of §9 are untouched;
the raw set is in `v5/` beside them). **Nothing was painted: $0.00 spent, no Rika credits.** The cursor in a
picture is an arrow the check draws where it holds the pointer (a capture of the viewport has none).

| Picture | Shows |
|---------|-------|
| `9_fire_cursor_over_a_fighter.png` | the fire's window, three spirits to give, the cursor over Pixolotl: his button lit |
| `9b_fire_after_two_clicks.png` | after a click on Pixolotl and one on a full Pomegraknight: one spirit left, the cursor over Cleopastar |
| `9c_fire_five_on_one_of_six.png` | a story patched to six spirits, five clicked onto one fighter: a small spirit and "×5" on its button |
| `10_help_out_fire.png` · `10b_help_in_fire.png` | the fire's window with the cursor on its "?" and the explanation out · the same window without |
| `10c_help_out_plantation.png` · `10d_help_out_chest.png` · `10e_help_out_altar.png` · `10f_help_out_team_build.png` | the other four windows with their "?" out |
| `11_plantation_known_and_random.png` | the plantation's panel: "4× A Weird Mushroom" under one slot, "random" under the other (Pixolotl's Wish marked random for the picture, §10.1) |
| `11b_plantation_empty_with_a_seed.png` · `11c_plantation_ripe.png` | two empty slots and a seed to plant · a ripe slot wearing "Harvest", a growing one beside it |

### 10.7 Files

New: `Scripts/UI/HelpMark.cs` (and its `.cs.uid`).
Changed: `Scripts/Nodes/Shelter/{FireSpiritPanel,PlantationPanel,SeaChestPanel,EnchantPanel}.cs` (`ShelterPanels`,
in the last, gained `TitleRow`, `HelpOf`, `Outlined`), `Scripts/Nodes/ShelterController.cs` (Team Build's "?", a
comment, and `ShowPlots` made public for the plantation's panel; the campfire's flow is untouched), `Scripts/Run/ItemLedger.cs` (`ExpectedHarvest`, `RandomHarvests`,
`RandomHarvestWord`), `Scripts/Run/Dev/{RecruitShelterCheck,RecruitShelterCheck.Hub,GameStartCheck}.cs`,
`Docs/NODES.gdd` (§5.0, §5.0c, new §5.0d, §5.5, §10, §11.5), `Docs/ITEMS.gdd` (one note), this file.
No save field, no numeric file, no `RunState` code changed. Not touched: `GameManager`, `RunOverController`, the
HUD, `RunState`'s checkpoint code, and the lead's files (as in §4).

### 10.8 For the lead to file

**The QA manual** (`40-QA.md`; §8a's entry, changed sentences). In the recruit and shelter check's entry: the
count is 5,095 (about 30 s); "the fire's window lists the team under the spirits, shows a split before it is made,
gives nothing until Done, says so before the player leaves with spirits in hand, and those are gone" becomes

> the fire's window shows each fighter of the team as one button under the spirits; the cursor over one lights it
> and gives nothing; a click gives it one spirit at once, and only one; the window has no other button but its way
> out and its "?"; the last spirit closes it by itself; its way out says what it costs, asks nothing, and the
> spirits left go to nobody; nothing is written while the window is open, and an Eidolon Shelter's fire crosses
> before the run takes the spirits; every window of the room (the fire's, the plantation's, a chest's, the
> altar's, Team Build) has a "?" beside its title whose explanation is out only while the cursor is over it, and
> none carries a paragraph (no line of its own over 90 characters); the most spirits a story's file may give (6)
> are laid out, all on one fighter's button too;

and "the plantation's slots stand in a row, in the room and in its panel, and show empty, half grown and ripe"
gains "and under each stands one line and nothing else: its expected harvest, "random" where it is drawn at
harvest, "empty" where nothing grows". Run it also after touching `HelpMark`, `ShelterPanels.TitleRow` or
`ItemLedger.ExpectedHarvest`. Its pictures `fire-before`, `fire-after`, `fire-warning` are gone; it saves
`fire2-hover`, `fire2-after-two-clicks`, `fire2-five-on-one`, `plantation2-known-and-random` and, for each window, `<name>2-help-out`
and `<name>2-help-in` (`fire`, `plantation`, `chest`, `altar`, `teambuild`). The start check's entry: 942 checks;
it also holds the "?" of the ship's sea chest and altar. For `CLAUDE.md`'s list, the recruit and shelter check's
line gains "a window's title or its question mark (`HelpMark`)".

**Caveats** (symptom, rule, why):

- **A floating panel sized by `ResetSize()` + `GetCombinedMinimumSize()` comes out thousands of pixels tall when it
  holds a wrapping `Label`** (`fableland-hud-ui`; it bounds v0.14.5's "a `TopLevel` control floats a panel" and is
  v0.12.10's letter-a-line again). Symptom: the "?"'s bubble was 458 × 5,292 px for five lines; the check said so
  ("the explanation must be out, under it and on the screen … at (368, 8), (458, 5292)"). A wrapping label asks for
  the height of its words at the width it has, and before it is laid out that is one letter a line; reading the
  label's own size back after setting it returns the same. Sizing from `Font.GetMultilineStringSize` then cut the
  last line (it wraps a little differently from the label; seen in a capture, not by the check). Rule: a plain
  `Panel`; give the label its width, ask `GetLineCount()` and `GetLineHeight()` (they shape the text at once),
  and size the label and the panel from that; never from a container's minimum, never from the label's size read
  back.
- **A hover can be held and checked headless** (`fableland-headless-checks`). Push an `InputEventMouseMotion` into
  the viewport at the control's centre: `mouse_entered` fires and `IsHovered()` answers on the next frame; push it
  on every frame waited (v0.13.5: in a window the real cursor takes a single push back). Move the cursor off when
  done, or the next section starts with a control still hovered. `HoverAt` / `HoverOn` in
  `RecruitShelterCheck.Hub.cs`.
- **A capture of the viewport has no cursor in it** (`fableland-dev-tooling`, captures). A picture that must show
  where the cursor is draws its own: `HoverAt` puts an arrow on a top `CanvasLayer` when `--shots` is given, and
  `NoCursor()` takes it away. Hold the pointer beside a small control's glyph, not on it (the arrow hid the "?").
- **A window that gives click by click keeps what it gave until it closes** (`fableland-run-saves`; the second
  half of "what a step gives comes after the save the step writes", §8). Giving at once in the run would have put
  an Eidolon Shelter's healing into the crossing's save beside a Blessing unspent. Rule: such a window shows each
  gift at once and hands the run the lot when it closes; the opener orders it against its save. Breaks r9 and r10
  fail it.
- **The mutation driver restores with `git checkout -- <file>`: commit before a mutation run**
  (`fableland-headless-checks`, mutation runs). Uncommitted lines of the broken file go with the mutant. (Noticed
  before it bit: the polish of the last hour was in three of the files to be broken.)
- **The engine's own button on a dark panel is the panel's colour** (`fableland-hud-ui`; seen in a capture). A
  small one standing by itself read as a line of words (the fire's way out, a seed's Plant). `ShelterPanels.Outlined`
  gives it a thin edge; a full-width Done and a Take beside an item read without.

### 10.9 My choices, for the owner (each marked "(mine; the owner's to change)" in `NODES.gdd` §5.0c, §5.0d, §5.5)

1. **Leaving the fire early is one click on a button that says its price** ("Leave the fire: 2 spirits will be
   gone"), with no question after it. The other honest way is a second step ("Leave? Yes / No"): one more thing to
   read and press, which the owner's words argue against.
2. **The window closes itself 0.7 s after the last spirit**, a beat to see it land.
3. **A click is final in the window; the run takes the spirits as the window closes** (§10.3).
4. **What a spirit would do stays on each button**: the pale stretch of the bar and one light line ("+45 HP").
5. **"empty" under an empty slot.**
6. **Seeds are planted from one row under the slots, into the first empty slot**; before, each empty slot had its
   own Plant buttons under it (which is what "nothing else under the slot" removes).
7. **A ripe slot is clicked to harvest**; before, a Harvest button stood under it.
8. **The plantation's news** ("Harvested 4× A Weird Mushroom — in the backpack now.") is told on the room's status
   line, over the panel, not in the panel.
9. **The bubble is the game's own**, out at once (the engine's tooltip waits half a second, for the whole game),
   in the windows' look, 430 px wide, under the mark.
10. **A question for the owner: which crop's outcome is random?** None is in the code today (§10.1), so "random"
    is under no slot. If it is the mushroom (its design gives each fruit a consequence rolled at harvest, not built
    yet; the kind and the number, 4× A Weird Mushroom, are fixed), one line in `ItemLedger.RandomHarvests` makes
    its slot say "random".

### 10.10 Not done, or not verified

- **Played by hand: no**, as in §9. The clicks, the hover and the "?" are a check's pushed mouse events (real
  motion, press and release through the viewport, headless and in a window), not a person's hand.
- **The "?" needs a cursor.** No key opens it; every window of the room is the mouse's already (§9).
- **The room's prompt and the confirmations keep their sentences** (§10.2).
- **Other window shapes**: 1152 × 648 only. The bubble keeps itself on the screen (under the mark, or over it at
  the screen's foot); the check holds that at this size.

