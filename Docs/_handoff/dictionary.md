# Hand-off: `dictionary` (v0.16), phase A

Branch `claude/v016-dictionary-6da165`, from v0.15.13 `81833d8`; unversioned commits. Phase A is
done. Phase B waits for the lead: data-core's loader and the round-3 kits must land first.

## What landed

| Piece | Where |
|---|---|
| The feature's GDD | `Docs/Dictionary.gdd` (fields, statuses, sources, the voice, the viewer, the check, five open questions) |
| 46 entries | `Data/Dictionary/{Protagonists,Bosses,Foes,Items,Realms}/*.json` |
| The reader (namespace `Fableland.Data.DictionaryData`) | `Scripts/Data/Dictionary/DictionaryBook.cs`: strict standard JSON, `_` notes stripped, words kept as a tree |
| The registries, as the dictionary sees them | `DictionaryRegistry.cs`: what exists in each registry's order; `item:` and `realm:` rows as trees |
| The numbers | `DictionaryNumbers.cs`: sources, placeholders, units by key suffix. `BalanceRaw` is **the seam** to data-core's `Balance.Raw`; until that lands it reads `Data/Balance` itself under T60 §3's rules (notes, `basedOn`) |
| The file seam | `DataFiles.cs`: `IDataFiles`, `ResDataFiles` (the only Godot in the Data folder) |
| The viewer | `Scripts/UI/Dictionary/DictionaryScreen.cs`, opened by the title's dictionary icon (`MenuController`); credits and trophy keep their "not built yet" |
| The check | `res://Scenes/Data/DictionaryCheck.tscn` (`Scripts/Data/Dev/DictionaryCheck.cs`), `-- --export <dir>`, `--shots=<dir>` in a window |

## The entries

Statuses: **in** = `inGame`, **proto** = `prototype`. Every protagonist ability has `labels: []`.

| Kind | File | id | Name | Status | Numbers |
|---|---|---|---|---|---|
| protagonist | Pomegraknight | Pomegraknight | Pomegraknight | in (Pome Grenade: proto) | Protagonists/Pomegraknight |
| protagonist | PumpKing | PumpKing | PumpKing | in | Protagonists/PumpKing |
| protagonist | Cleopastar | Cleopastar | Cleopastar | in | Protagonists/Cleopastar |
| protagonist | Pixolotl | Pixolotl | Pixolotl | in | Protagonists/Pixolotl |
| protagonist | SifuPangda | Sifu Pangda | Sifu Pangda | in (ult, arrival: planned) | Protagonists/SifuPangda |
| boss | PumpKing | boss_pumpking | BOSS PumpKing | in | Bosses/PumpKing |
| boss | Ferryman | z6_ferryman | The Ferryman (渡魂人) | in | Bosses/Ferryman |
| boss | Weigher | z6_weigher | The Weigher of Hearts (称心官) | proto, borrows boss_pumpking | Bosses/Weigher |
| boss | MengPo | z6_meng_po | Meng Po of the Naihe Bridge (孟婆) | proto, borrows | Bosses/MengPo |
| boss | Xolotl | z6_xolotl | Xolotl, the Soul-Dog of Mictlan (冥犬修洛特) | proto, borrows | Bosses/Xolotl |
| boss | StingyJack | z6_stingy_jack | Stingy Jack, the Lantern Wanderer (守灯杰克) | proto, borrows | Bosses/StingyJack |
| boss | Unwritten | z6_unwritten | The Unwritten (无名者) | proto, borrows (its Styx Tide is in the game) | Bosses/Unwritten |
| boss | Preta | z6_preta | Preta, the Hungry Ghost (饿鬼) | proto, borrows | Bosses/Preta |
| boss | Asura | z6_asura | Asura of Wrath (修罗) | in | Bosses/Asura |
| boss | Boar | z6_boar | The Boar of Delusion (痴猪) | proto, borrows | Bosses/Boar |
| boss | FallenDeva | z6_fallen_deva | The Fallen Deva (衰天) | proto, borrows | Bosses/FallenDeva |
| boss | OxHorse | z6_ox_horse | Ox-Head and Horse-Face (牛头马面) | proto, borrows | Bosses/OxHorse |
| boss | Mara | z6_mara | Māra Pāpīyas (天魔波旬) | in | Bosses/Mara |
| foe | Crab | crab | Crab | in | Foes/Crab |
| foe | Seagull | seagull | Seagull | in | Foes/Seagull |
| item | TwistedReality … RottenMushroom | the 14 `ItemCatalog` ids | the catalog's names | in | item:&lt;id&gt; |
| realm | Starland, HollowCastle, VanillaKindom, TheDeserted, PalaceOfLooing, BanbooMaze, KingdomOfHorror, TheForgotten | SL HC VK TD PL BM KH TF | the pool's names, verbatim | in | realm:&lt;abbr&gt; |
| realm | VoidFrontier, Avici | void_frontier, avici | The Void Frontier, Avīci | in | realm:&lt;id&gt; |
| realm | BlackPrison, Duat | realm.kh.black_prison, realm.pl.duat | The Black Prison, The Duat | in | realm:&lt;id&gt; |

The nine borrowed-kit bosses list their designed moves with `status: designed` and no input. A
designed move whose GDD gives only a name has a one-line reading of that name (below).

## Lore and words written beyond the GDDs (for the owner to read)

The GDDs give the protagonists' and zone 6's lore; I quoted or paraphrased those. These are mine:

- **Summaries I composed** from a GDD's facts, with one image of my own each:
  - the Ferryman "ferries souls across the Styx";
  - the Weigher "weighs your heart on a balance";
  - Xolotl "guides the dead through Mictlan";
  - Preta "a hungry ghost whose belly is never full";
  - the Asura "a six-armed demigod";
  - the Fallen Deva "too proud to fall";
  - Ox-Head and Horse-Face "only one of them is real".
- **One-line readings of move names** the GDD gives without a description:
  - Feather Fan, "A fan of feathers"; Devourer's Jaws, "The jaws of the Devourer";
  - Ladle Sweep, "A sweep of the iron ladle"; Bridge Mist, "Mist rolls over the bridge";
  - Pounce, "He pounces on you"; Lightning Howl, "A howl that calls lightning";
  - Lantern Step, "He steps away by his lantern's light";
  - Spew, "It spews what it swallowed"; Hungry Grasp, "A grasping reach";
  - Mirror Herd, "A herd of mirror images";
  - Heavy Halo, "Its halo comes down heavily"; Wilting Garland, "A wilting garland";
  - Chain Hook, "A chain hook thrown at you"; Trident Feint, "A trident thrust that may be a feint".
- **Every item's `summary`** (`ITEMS.gdd` has no item lore):
  - TwistedReality: "turns time back once, and builds bridges of Eidolon";
  - FanChen's Heart: "a frozen heart that turns the cold into healing";
  - Yukai's Rope: "a grappling rope";
  - the Kashaya: "a monk's robe, stained and forgotten" ("stained" comes from its icon's file name);
  - Pome's Bravery: "Pomegraknight's courage in a fruit";
  - Pome's Seed: "plant it, and bravery grows back";
  - THE VOID: "a curse you can never put down";
  - Blessing of Shieldon: "lends another item's passive to the whole team";
  - Pixolotl's Feather: "a feather that remembers this morning";
  - Pixolotl's Wish: "a spent feather's wish";
  - QiongFeng Emperor's Claw: "a loong emperor's claw that tears a fallen realm open";
  - the mushrooms: plain paraphrases of their effects.
- **PumpKing's lore**: "He rules the Kingdom of Horror from his castle in the Dark Wood. Beat him there
  and he joins you." This is put together from FOES §8.3, the BossTable comment and NODES.
- **Everything else** is the GDDs' own words, lightly cut:
  - Pomegraknight's quest (MapGDD §1);
  - the protagonists' personalities, Sifu's quote, Cleopastar's three myth lines, Pixolotl's marigold path;
  - the Unwritten and Māra (Zone6, Mara);
  - the realms' taglines (RealmStyleBible §3–§7C).

## GDD and code disagreements (the entries follow the code)

1. **Cleopastar's home:** `Cleopastar.gdd` says Palace of LOOING (PL), but `WorldDef.Pool` makes her
   Starland's (SL, provisional, TBD #37). Her Duat is `realm.pl.duat`, so her sub-realm sits under PL
   while she is SL's.
2. **Pixolotl's home:** `Pixolotl.gdd` says "Not Found (origin unknown; not presently in the world
   pool)". The code and MapGDD say The Forgotten (TF).
3. **Sifu Pangda's home:** `Sifu Pangda.gdd` says Gui Lin (GL). The code says Banboo Maze (BM),
   provisional (TBD #38).
4. **The Forgotten Kashaya's passive:** `ITEMS.gdd` §7.10 has thorns ("bounce back 50 %"). The
   catalog has extra damage on your melee hits.
5. **Item names:** the catalog's are "Blessing of Shieldon" and "QiongFeng Emperor's Claw". The GDD's
   "The Blessing of Shieldon" and "QiongFeng Emperor of LOONG's Claw" are kept as `altNames`.
6. **A Weird Mushroom's outcome (f)**, an extra held slot, rolls as (e) in the code. The entry
   leaves (f) out.
7. **The seagull's poop:** FOES.gdd §2 unlocks Skill 1 at level 4, but §4 and the code give the poop
   from level 1. `SeagullFoe.cs`'s header comment still says "lv4+" (stale).
8. **Māra's Hand of the Wheel:** `Mara.gdd` §6 says "never during the Interval". `Mara.cs` says
   never in the human **or the gods'** realm.
9. **The Tempter's Offering** is "optional, the first thing to cut" in Mara.gdd §7.5, but
   `OfferingBowl.cs` exists. The entry lists it as a phase. Phase B should confirm it is wired.
10. **T60 §3's example** puts Boss PumpKing's Shift cooldown under `skill2`. His Shift is `skill1`
    (`ControlAction.Skill1` is the Shift key); data-core has been told (notes folder).

## Choices T60 left open (made, so the lead can rule)

- **`realm:<id>`** takes a world's abbreviation, a zone-6 variant's id or a sub-realm's id: zone 6's
  variants all share `XX`.
- **Extra optional fields**, all in Dictionary.gdd §2:
  - protagonist `race`, `personality`;
  - ability `parts`, `lore`, `status`;
  - boss `fieldsKitOf`, `penalty`;
  - foe ability `unlock`;
  - realm `miniBosses`, `openedBy`.
- **An ability status `planned`** for a slot with no design: Sifu Pangda's ultimate and arrival.
  Sifu has no arrival effect in the code.
- **A stand-in boss** says so in `fieldsKitOf`, not in its prose (no dev notes). The check holds
  `fieldsKitOf` to `BossTable` (same scene as the stand-in) and makes such a boss a `prototype`.
- **A protagonist's `boss`** is the `BossTable` id (`boss_pumpking`).
- **`item:<id>`'s tree** carries the cooldowns (`cooldownSec`, `cooldownDays`: a `Days` suffix I
  added) and the catalog's own passive and skill lines, `passiveText` and `skillText`. Most item
  numbers are still `ItemRuntime` constants (T60 §9), and the catalog's words are where a player reads them today.
- **The foe roster** is `DictionaryRegistry.Foes`: the game has no registry of foe kinds. The check
  builds each foe's scene and asks its `FeedbackId`.
- **The protagonist roster** is read from `Fableland.Debug.ProtagonistRoster`, a Debug-layer class.
  A Data-layer roster would be cleaner (a follow-up for the lead).
- **Repeated facts are held equal by the check:**
  - a world's `colour` against `WorldDef.Color`, within 1/255;
  - an item's `art.icon` against the catalog's `IconPath`;
  - a home realm, a boss's role and realm, an item's domain, tags and owner;
  - a world's boss and law, a zone-6 variant's gates.
- **Boss and foe abilities** carry `labels: []` too.
- **An item's `description`** is its summary sentence. `effect` says what it does.

## Phase B notes

- **Pixolotl is written to round 3's ledger**, which is still being built:
  - her Shift rewind takes reduced damage, not none (`r2-pixo-foesact`);
  - the arrival bubble takes the crowd control instead of her (`r2-pixo-cc`);
  - it bursts at the end of its life (`r2-pixo-burst`).

  Re-read `Docs/_handoff/pixo-rewind.md` when it lands.
- **PumpKing and Cleopastar** are written from their round-3 branches (boss Shift 10 s, volley 20°,
  the 25 % rule; the Duat's live view).
- **Numbers:** data-core's part 1 is on `claude/v016-data-core-de2c7c`: `Fableland.Data.Balance` in
  `Scripts/Data/Balance.cs`. Set `DictionaryNumbers.BalanceRaw = path => Balance.Exists(path) ?
  Balance.Raw(path) : null`. Delete `ReadMerged`, and make missing numbers
  errors (`DictionaryCheck.MissingNumbersAreErrors`) for the identities that have files.
- **Placeholders:** the protagonist and boss prose has none yet, deliberately, until the key names
  exist. Add them where a number reads better than a word.
- **data-core's names, checked against its branch:** its protagonist and foe files match the paths
  here. Its unlock table is `unlocks` (the foes' references now say `Shared/FoeLevels#unlocks.skill1`),
  and the foes' passives have sections of their own (`passive` for the crab, `flight` for the gull),
  which the entries now name. Bosses come in its part 2. Every path the dictionary points at is in
  the notes folder (`dictionary.md`).
- **Not verified: an exported build.** The repo has no `export_presets.cfg` yet. The dictionary reads
  `res://Data/**/*.json` with `FileAccess`/`DirAccess`, as the maps are read, so whoever adds a preset
  must put `*.json` in its include filter.

## KNOWLEDGE caveat texts (for the lead to paste; v0.16, the dictionary)

Four bugs, fixed before the commit: three in the layout, found in the first windowed pictures, and
one in a namespace, caught before merging.

- **A full-screen overlay on the title stays under the debug toggle** (v0.16, the dictionary).
  - Symptom: the dictionary covered the title, but the DBG button still showed on top of it.
  - Rule: an overlay that must cover a screen gets its own `CanvasLayer`. The dictionary's is layer
    90: above `DebugManager`, under the pause menu's 100.
  - Why: `DebugManager` is an autoload `CanvasLayer` (layer 1), and a `Control` child of the scene
    draws on layer 0, whatever its order among its siblings.
- **The default theme's `Panel` is translucent** (v0.16, the dictionary).
  - Symptom: the title's painting showed through the dictionary's text.
  - Rule: put an opaque `ColorRect` under a full-screen panel in the default theme.
- **A `SplitContainer` splits in the middle even when only one side expands** (v0.16, the dictionary).
  - Symptom: the words got half the pane, and an empty numbers tree took the other half.
  - Rule: for a fixed share, use a `VBoxContainer` with `SizeFlagsStretchRatio` (the viewer's words
    2.2, numbers 1), or set `SplitOffset` explicitly.
- **A namespace named after a common type shadows it for its parent namespace** (v0.16, the
  dictionary; caught before merging).
  - Symptom: none yet. `Fableland.Data.Dictionary` would have made a bare `Dictionary` in any
    `Fableland.Data` file (Godot's non-generic one, `nameof(Dictionary)`) resolve to the namespace.
    Generic uses still compile, which is why the build was green.
  - Rule: name a namespace so it cannot be a type's name. The dictionary's is
    `Fableland.Data.DictionaryData` (its folder stays `Scripts/Data/Dictionary/`).

Rules the build stood on, worth keeping:

- **A JSON number's text is the safe way to read it.** `JsonValue.TryGetValue<double>` fails on a
  value made from an `int` or a `float` in C#. `double.Parse(node.ToJsonString(), Invariant)` works
  for any number node. Put a `float` into a `JsonObject` as a `float`: widened to `double` first,
  `0.8f` prints `0.800000011920929`. On a string, `JsonNode.ToString()` gives the raw text;
  `ToJsonString()` quotes it.
- **A `RichTextLabel` with BBCode reads `[` in content as a tag.** Escape shown text with `[lb]`
  (`DictionaryScreen.Esc`); a name with brackets would otherwise vanish or break the pane.
- **Overloading an inherited name on a Control is a trap,** even when it compiles: `Show(page, i)`
  sits beside `CanvasItem.Show()`. The viewer names its own `ShowEntry`/`SelectEntry` (CLAUDE.md:
  don't shadow inherited members).

## Checks

All runs used a scratch HOME; the owner's `user://` was never touched. `--import` ran once first
(10 s).

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | succeeded, 0 warnings |
| `res://Scenes/Data/DictionaryCheck.tscn` (headless, `-- --export`) | **PASS**: 46 entries (5 protagonists, 13 bosses, 2 foes, 14 items, 12 realms), 1804 checks, **0 errors, 27 warnings** |
| `res://Scenes/Testing/TestingCheck.tscn` | **OK** (90 checks) |
| `res://Scenes/Run/RunWalkCheck.tscn` | **OK** (2163 checks, 8 worlds) |
| `res://Scenes/Dev/MainPageCheck.tscn` (the title page) | **clean** |

- **The 27 warnings** are all expected: 20 numeric files not written yet (5 protagonists, 13
  bosses, 2 foes) and 7 `Shared/FoeLevels` unlock references. No prose types a number.
- **The export** wrote `dictionary.json` (130 KB) to a scratch folder; it is not committed. The lead
  can make one with `-- --export <dir>`.
- **The run checks** ran on `b2f2b00` and again on the final code (TestingCheck OK, 90 checks;
  RunWalkCheck OK, 2163 checks, 68 s).
- **MainPageCheck** prints a `SaveGame` error and a stack trace from its own deliberate "broken last
  save" probe; that is not from this branch.
- **Engine noise:** every run prints `Command or Control autoremapping is enabled` at startup; the
  plain `--import` prints it too.

## Pictures

In `Docs/_handoff/dictionary/`, taken by `DictionaryCheck --shots=` in a 1600×900 window:

| File | Shows |
|---|---|
| `01_protagonist_pomegraknight.png` | the Protagonists tab, the top of an entry: epithet, status, summary, description, lore; the numbers pane says the file is not written yet |
| `02_protagonist_pixolotl_abilities.png` | abilities with their input's current key (J / Left Mouse Button, Shift), their numbers section and the empty label row |
| `03_realm_banboo_maze.png` | a realm whose `realm:BM` numbers resolve: the row as a tree (colour, home, the capital's boss, the Qinggong law) |
| `04_item_twisted_reality.png` | an item: `{cooldownDays}` filled as "4 days" in the prose, the catalog row as a tree |

To open it in the game: F5 → the title → the dictionary icon (bottom-left, the fifth). Esc or Back
returns.

## Phase B (2026-12-03, on v0.16.5 `802e369`)

The integrator branch was a fast-forward: my branch was its ancestor. Unversioned commits follow.

### What changed

- **The numbers come through data-core's loader.** `DictionaryNumbers.BalanceRaw` is now
  `path => Balance.Exists(path) ? Balance.Raw(path) : null`, and the stand-in reader (`ReadMerged`,
  `Files`) is gone. A broken file shows the loader's own message (`BalanceException` already names the
  file and the key path). A key ending in `PerSec` reads "/s".
- **Missing numbers are errors for the protagonists and the foes.** This is
  `DictionaryCheck.MissingNumbersAreErrorsFor = { protagonist, foe }`. It covers a missing file, a
  section an ability names, a `FoeLevels` reference and a placeholder's value. The bosses stay
  warnings: when data-core's part 2 lands, add `"boss"` to that set (one word) and repoint any boss
  path that differs.
- **Every protagonist and foe ability names its real section.**
  - The passives that have no `passive` section point where their numbers live:
    - Pomegraknight's Pomegranate Shell → `statuses.burning`;
    - PumpKing's Pumpkin Shell → `skill2` (the pumps' shield);
    - Cleopastar's Starlight Charge → `magazine`.
  - The foes' passives point at their own sections: the crab's Soft Shell → `passive.softShell`, the
    gull's Flight → `flight`.
  - Keen Sight → `sight.improved`.
  - The rest already matched `ControlAction`: `skill1` = Shift, `skill2` = E, and Pixolotl's tape is
    `passive.tape`.
- **Placeholders where a number reads better than a word,** 60 in the protagonists and foes, every
  one resolving. Examples:
  "on fire for 5 s", "a soul for 4 s … at 10.5 m/s", "Glows, up to 5, which come back one every
  1.5 s", "40 % less damage", "a cone of 60° … deal ×2 damage", "turns red for 1 s, then dashes …
  at 30 m/s". The boss entries have none yet: their keys do not exist.
- **Pixolotl, rewritten to round 3** (`pixo-rewind.md`, Round 3; `Pixolotl.gdd` v1.7):
  - **Shift:** while the tape rolls she takes less damage, and what she takes is banked until she
    arrives. Shoves and stuns do not take hold. Her arrival heal counts only what she lost before
    the tape began to roll.
  - **The arrival bubble:** the first crowd control aimed at her does not land; the bubble takes it
    and bursts. Left alone, it bursts at the end of its life.
  - **The ultimate:** the trails and figures stand as the bubble forms; a figure the body is carried
    back to snaps, folds and scatters. The ultimate's name is no longer a proposal; the entry never
    called it one.
- **Docs:** `Dictionary.gdd` §6 and `40-QA.md` §2 now say which kinds' missing numbers fail.

### Checks (phase B)

All runs used a scratch HOME. `--import` ran once after the merge.

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | succeeded |
| `res://Scenes/Data/DictionaryCheck.tscn` (`-- --export`) | **PASS**: 1910 checks, **0 errors, 13 warnings**. The warnings are the 13 boss numeric files, not written yet |
| `res://Scenes/Data/BalanceCheck.tscn` | **OK** (91 checks, 9 files) |
| `res://Scenes/Testing/TestingCheck.tscn` | **OK** (90 checks) |
| `res://Scenes/Dev/MainPageCheck.tscn` | **clean** |

RunWalkCheck was not run: phase B touched no registry.

### For the lead

- **A stray import file:** `Scripts/Data/Numbers/Protagonists/PumpKingNumbers.cs.uid` was made by my
  `--import`. The integrator branch has the script without its `.uid`. I left it uncommitted, as it is
  not mine; commit the one your own import makes.
- **When data-core's part 2 lands:**
  - merge it;
  - check the boss paths (`Bosses/PumpKing`, `Ferryman`, …; the notes folder lists them) and each boss
    ability's section (`ba`, `skill1`, `skill2`, `ult`, `passive`, `signature`, `ram`);
  - add `"boss"` to `MissingNumbersAreErrorsFor`;
  - add placeholders to the boss prose.

## Final pass (2026-12-03, on v0.16.7 `896716f`)

The integrator branch was a fast-forward again. data-core's part 2 put every `BossTable` row's file in
`Data/Balance/Bosses/`, and its names are exactly the ones the entries already pointed at.

### What changed

- **The bosses' numbers are errors when missing:** `"boss"` joins `MissingNumbersAreErrorsFor`.
- **The one allowed warning is Boss PumpKing's kit sections.** His file has only `boss` and
  `magazine` until the pumpking session's step 2 lands (`basedOn` the protagonist, a patch, a
  `brain`). `DictionaryCheck.PendingSectionsFor = { "boss_pumpking" }` keeps his four missing sections
  (`ba`, `skill1`, `skill2`, `ult`) a warning. **The flip, when step 2 lands:** remove that one id.
- **Every boss ability names its real section:**
  - the Ferryman: `ba`, `skill1`, `skill2`, and the Skiff Ram in `skill3`;
  - the Asura: `ba`, `skill1`, `skill2`, `passive`;
  - Māra: `ba`, `skill1`, `skill2`; his Wheel of Becoming reads `realms`, what each realm does to
    him (the wheel's own geometry stays in `WheelTable`, code);
  - the Unwritten's Styx Tide and Rising Tide have no section (the tide stays in code), so their
    `numbers` is null;
  - the nine stand-ins' designed moves have none, as before.
- **Placeholders in the boss prose:** 41 in the three kits and Boss PumpKing's `differences`. For
  example: "a cone 5 m deep … for 30", "150 of your ultimate charge", "within 14 m … for 2.5 s",
  "below 50 % of his health … every 15 s", "600 HP at the lowest foe level … scaled by 0.6 … at
  10 /s".
- **A unit bug, fixed:** a key ending in `PerSec` is a rate, and is now checked before `Sec`.
  `ultRingPerSec` read "10 s"; `decayPerSec` and `hoverBobsPerSec` had the same fault.
- **The viewer:**
  - a boss's own `boss` block opens its numbers tree, because the merged `body` under it is the
    shared fighter's;
  - a player's keys are shown only on a protagonist's abilities: a boss's brain presses its buttons.

### Not included: the boss crab

`Bosses/BossCrab.json` is not a `BossTable` row, and neither the dictionary's registries nor its
foe roster cover it. It is the fallback fighter for a node that names no boss, so it has no entry.
If the owner wants it listed, add it to `DictionaryRegistry.Foes` (as `foe/boss_crab`) and write an
entry.

### For the owner

- **Pomegraknight's walk:** `Pomegraknight.gdd` says 8 m/s; her numeric file, which carries what the
  game plays, says 10 m/s. The dictionary shows 10. The GDD is stale, or the number is wrong.
- **A zone-6 kit's merged `body.hp` is the shared fighter's 200;** its bulk is `boss.baseHp`. The
  tree now shows the `boss` block first so nobody reads 200 as the Ferryman's health.

### The export

`DictionaryCheck -- --export` wrote the whole dictionary, resolved (words, placeholders filled, numbers
as trees, input keys, unlock levels), to:

`/private/tmp/claude-501/-Users-cyclops-fableland--claude-worktrees-v016-dictionary-6da165/e5cff5b9-81a3-4ca1-9de4-04eed62ab71f/scratchpad/export_final/dictionary.json`
(179 KB, 46 entries)

That folder is this session's scratch space, so a reboot can clear it. To make a fresh one:

```bash
Godot --headless --path . res://Scenes/Data/DictionaryCheck.tscn -- --export /abs/dir
```

### Checks (final pass)

All runs used a scratch HOME; `--import` ran after the merge.

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | succeeded |
| DictionaryCheck (`-- --export`) | **PASS**: 1967 checks, **0 errors, 4 warnings**, all Boss PumpKing's pending kit sections |
| BalanceCheck | **OK** (169 checks, 23 files) |
| TestingCheck | **OK** (90 checks) |
| MainPageCheck | **clean** |

### Pictures (final pass, replacing phase A's)

In `Docs/_handoff/dictionary/`, 1600×900, every one with real numbers:

| File | Shows |
|---|---|
| `01_protagonist_pomegraknight.png` | her abilities with filled numbers (×1.5, 2.5 s, 3 s), her keys and empty label rows; her numbers tree |
| `02_boss_ferryman.png` | the Ferryman's abilities with filled numbers (5 m, 30, 150, 14 m, 2.5 s, 16 m/s); his tree with the `boss` block first (600 HP, ×0.6 damage, 0.4 knockback) |
| `03_item_fanchens_heart.png` | an item: its effect, how to get it, and its catalog row (cooldown 30 s, the tooltip's lines) |
| `04_realm_banboo_maze.png` | a world: its row as a tree, with the Qinggong law (1 more jump, ×0.75 height) |

## v0.17: the law (2026-12-04, on v0.17.0 `c4f216a`)

The owner answered the v0.16 review page, and the lead passed on four answers for the dictionary:
v16-fields, v16-look, v16-lore and v16-bosscrab, plus v16-homes. The branch fast-forwarded to v0.17.0.
Commits, unversioned:
- `6463f0e`: the templates, the tool, the entries;
- `ed6f79c`: the check and the viewer;
- `592eadb`: the pictures;
- this section's commit.

### What changed

- **The law** (`Docs/Dictionary.gdd` §2, the owner: "every file follow the same law"):
  - There is one template per kind, and one for abilities, in `Data/Dictionary/_Templates/`, a folder the
    reader never reads.
  - Each template value says the key's type and its empty value: `""` text, `null` a reference, `[]` a
    list of text, `{…}` an object, `[{…}]` a list of such, `["@Ability"]` abilities.
  - `art` is one block for every kind: `picture` (the big one) and `icon` (beside the name).
- **All 46 entries were rewritten to their templates by script.**
  - Every key is now in every file, in one order per kind, in canonical form.
  - No words changed beyond the lore cuts below: a missing key arrived empty, and a `null` where the law
    wants text became `""` (a zone-6 boss's `differences`, a sub-realm's `abbr` and `colour`).
- **`Tools/dictionary/dictionary.py`:**
  - `new <kind> <FileName> --id … --name …` writes an empty entry from its template;
  - `format` rewrites in canonical form and the template's order, and adds missing keys empty;
  - `check` reports, for any file.
- **DictionaryCheck holds the law** as an error for every kind: a missing, extra or out-of-order key, a
  wrong type, or a file not in canonical form. `DictionaryLaw.Canonical` is byte for byte what the tool
  writes. I mutation-tested it: one file each with a swapped order, an extra key, a missing key, a wrong
  type and an escaped `ī`, and each failed by name.
- **Art filled** wherever the repo has it:

  | Kind | `picture` and `icon` |
  |---|---|
  | protagonists | their poster and their full-health mugshot (as before) |
  | Boss PumpKing | his poster and his mugshot |
  | the Ferryman, the Asura | their sprites |
  | the crab, the boss crab, the seagull | `Foes/Crab/crab_still.png`, `Foes/Seagull/seagull_still.png` |
  | 12 items | their catalog icons |
  | five worlds | their save-book pages (`UI/SaveBook/page_<abbr>.png`) |
  | the Palace of LOOING | the Cloud Court's page (`page_CC`): the save book's picture of that world's sky district |

  Empty, because the repo has no art for them: the other ten bosses, Blessing of Shieldon, A Rotten
  Mushroom, HollowCastle, TheDeserted, the two zone-6 variants and the two sub-realms.
- **The viewer:**
  - each page opens with its `art.picture`, and each name in the list has its `art.icon`;
  - an empty text reads "not written yet";
  - a field that names another entry shows its name and other names;
  - the skill labels are still drawn as pictures, under the law (picture 01).
- **The boss crab** is `foe/boss_crab` (`Foes/BossCrab.json`), numbers `Bosses/BossCrab`. It is in the
  foe roster, and its scene's `FeedbackId` is `boss_crab`. Its words come only from `BossCrab.cs`, FOES
  §8.1 and its numeric file: "the crab, enlarged", ×2 its size and ×8 its health (placeholders), the
  fallback when a boss cannot be loaded. It keeps the crab's five abilities and their unlocks, and its
  status is `prototype`.
- **Wu Lin** (v16-homes: "Sifu in Wu Lin"): the Banboo Maze's other names are now "Wulin (武林)" and
  "Wu Lin". Sifu Pangda's page shows his home as "Banboo Maze (also Wulin (武林), Wu Lin)". The game's
  homes stand.

### Every line removed (v16-lore: "No need to add those. I haven't decide those enemies yet.")

The invented image cut from seven summaries, the GDD facts kept:
- The Ferryman: "A hooded giant in a skiff who ferries souls across the Styx, and takes his toll from
  your power." → "A hooded giant in a skiff who takes his toll from your power."
- The Weigher of Hearts: "A jackal-headed judge who weighs your heart on a balance." → "A jackal-headed
  judge with a balance."
- Xolotl: "The skeletal dog-god who guides the dead through Mictlan." → "The skeletal dog-god of
  Mictlan."
- Preta: "贪 Greed: a hungry ghost whose belly is never full." → "贪 Greed: a hungry ghost."
- Asura of Wrath: "嗔 Anger: a six-armed demigod who grows faster the more it is hurt." → "嗔 Anger:
  six-armed, it grows faster the more it is hurt."
- The Fallen Deva: "慢 Pride: a god in the five decays, too proud to fall." → "慢 Pride: a god in the five
  decays."
- Ox-Head and Horse-Face: "疑 Doubt: two wardens of hell, and only one of them is real." → "疑 Doubt: two
  wardens of hell."

Fourteen move readings, each now an empty description ("not written yet" in the viewer):
- the Weigher's Feather Fan ("A fan of feathers.") and Devourer's Jaws ("The jaws of the Devourer.");
- Meng Po's Ladle Sweep ("A sweep of the iron ladle.") and Bridge Mist ("Mist rolls over the bridge.");
- Xolotl's Pounce ("He pounces on you.") and Lightning Howl ("A howl that calls lightning.");
- Stingy Jack's Lantern Step ("He steps away by his lantern's light.");
- Preta's Spew ("It spews what it swallowed.") and Hungry Grasp ("A grasping reach.");
- the Boar's Mirror Herd ("A herd of mirror images.");
- the Fallen Deva's Heavy Halo ("Its halo comes down heavily.") and Wilting Garland ("A wilting
  garland.");
- Ox-Head and Horse-Face's Chain Hook ("A chain hook thrown at you.") and Trident Feint ("A trident
  thrust that may be a feint.").

Kept, by the lead's reading: the items' summaries and PumpKing's lore, which are not enemies. Also kept:
every move description a GDD gives (Judgement, Soup Lob, Carry, Ember Toss, Lights Out, Gorge, Blind
Charge, Mire, Pride's Armour, Two Minds).

### Choices made (the law left them open)

- **Items, bosses with a sprite, foes and realms** use one picture for both `picture` and `icon`; only
  the protagonists and Boss PumpKing have two.
- **The Palace of LOOING's picture is the Cloud Court's page.** That page is the save book's only
  picture of the world, and it shows its sky district, not Loong's Nest.
- **An ability's `status` is `""`** when it is its entry's; **`unlock` is `""`** except on a foe.
- **The boss crab's habitat** is all eight worlds, since its fight can be staged on any map. Its name is
  "Boss Crab" (the class's), as the game names it nowhere else ("the BOSS" on the bar).
- **Wu Lin** is an added other name rather than a rename.

### KNOWLEDGE caveat texts (v0.17, the dictionary; four, each found and fixed in this pass)

- **A template's own notes are not part of the shape it describes.**
  - Symptom (caught before the first run): the Ability template starts with `_about`, like every file,
    and a tool that used it as an ability's shape would have added `"_about": ""` to every ability in
    every entry.
  - Rule: a shape read from a template file drops the file's own `_about`
    (`DictionaryLaw.AbilityShape`, `dictionary.py ability_shape`).
- **An implicitly typed array of tuples with a null in every element does not compile** (CS0826, "No
  best type found").
  - Symptom: the check's picture list failed to build once its last non-null `scrollTo` became null.
  - Rule: give such an array its type: `new (string, string, string, string)[] { … }`.
- **A migration that adds a file after its passes over the others skips those passes for it.**
  - Symptom: the boss crab, written by the migration after its art pass over the 46 files, came out with
    empty art. The law and the check were green, since empty art is lawful; only its missing icon in the
    viewer's picture showed it.
  - Rule: run every pass over the new file too, and list what is empty afterwards. An empty value the
    law allows is not proof that nothing is missing.
- **One canonical form for a file that a tool writes and a check reads.**
  - Rule: define it once and match it byte for byte. The dictionary's is Python's `json.dumps(…,
    indent=2, ensure_ascii=False)` plus a newline: escapes only `"`, `\`, `\b\f\n\r\t` and `\u00xx`
    (lowercase) below 0x20, everything else literal. `DictionaryLaw.Canonical` writes the same.
  - Why: a check that re-serialises with System.Text.Json would differ on escapes and new lines, and fail
    files the tool calls clean.

### Checks (v0.17)

All runs used a scratch HOME, one at a time. `--import` ran after the merge and again for
`DictionaryLaw.cs.uid`.

| Check | Result |
|---|---|
| `dotnet build Fableland.csproj` | succeeded |
| `Tools/dictionary/dictionary.py check` | the law holds (47 files) |
| DictionaryCheck (`-- --export`) | **PASS**: 47 entries (5, 13, 3, 14, 12), 2173 checks, **0 errors, 0 warnings** |
| HudCheck | **OK** (35 checks) |
| BalanceCheck | **OK** (169 checks, 23 files) |
| MainPageCheck | **clean** |

The export is at
`/private/tmp/claude-501/-Users-cyclops-fableland--claude-worktrees-v016-dictionary-6da165/e5cff5b9-81a3-4ca1-9de4-04eed62ab71f/scratchpad/export_v017/dictionary.json`,
in my scratch space.

### Pictures (v0.17, replacing the final pass's)

In `Docs/_handoff/dictionary/`, 1600×900:

| File | Shows |
|---|---|
| `01_protagonist_pomegraknight.png` | her poster at the top; the list's mugshots; Blush and Pome Seed Eruption with their skill labels drawn |
| `02_boss_ferryman.png` | the Ferryman's sprite and his cut summary |
| `03_foe_crab.png` | the crab's sprite, the foes' list (crab, seagull, boss crab) |
| `04_item_fanchens_heart.png` | the item's icon as its picture, the list's icons, its catalog row |
| `05_realm_banboo_maze.png` | the save book's scroll picture, "Also: Wulin (武林) · Wu Lin", the realms' list with their pages |
