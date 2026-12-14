# T60 — Data files: a numeric file per identity, and the dictionary (v0.16)

Designed 2026-12-03 by the lead, as the owner asked: "Suppose you are a senior game designer and
handle the data structure." Their brief for v0.16, verbatim:

> The whole job of 0.16 is to complete the "dictionary" of everything, foes, protagonists, items,
> boss and realms. I haven't design how the dict shall look like, now just include all the
> information (like description, numerics, etc) and leave room for labels of protagonists skill
> (haven't designed yet, placeholder). Meanwhile, seperate the code and the numeric files. We need
> to create a numeric file for each identity (protanogist, boss, foes) so in the future it would
> be easy to adjust.

This is the "later migration" `30-DATA-AND-BALANCE.md` §2 promised: balance leaves C# for data
files, behind a lookup API. The dictionary is the main page's fifth icon (`MainPage.gdd` §5),
which says "not built yet" today.

---

## 1. Where a number or a word lives

| What | Lives in | Example |
|------|----------|---------|
| A **balance number**: anything that changes how a fight plays | the identity's **numeric file**, `Data/Balance/…json` | HP, damage, speeds, cooldowns, durations, ranges, hit and trigger sizes, counts, chances, stack tables, poise, charge rates, a brain's thresholds |
| A **word** a player reads about an identity | its **dictionary entry**, `Data/Dictionary/…json` | name, summary, description, lore, ability names and text, skill labels |
| The physical model | `Scripts/Foundation/Units.cs` (tier 1, unchanged) | 64 px/m, g, jump speed |
| How it looks and sounds | the presentation tables (`FeedbackTable`, the VFX and audio directors' tables) | particle counts, colours, shader parameters, cue timings |
| Engineering constants | code, next to their use | collision layers, pool sizes, epsilons, probe margins |
| Wiring | `[Export]` on the scene | node paths, scene references, spawn markers |
| Identity and wiring rows | the registries in `Scripts/Data/` | a boss's scene path, world, role; an item's behaviour id |

**The rule for the grey zone:** a size that is a hitbox is balance; the picture of it is
presentation. When a drawing must match a hitbox, derive it from the balance number, never a copy.
When in doubt, a number that a designer would ever want to tune goes to the numeric file.

## 2. The folder

`res://Data/` is new, at the repo root: data, not code.

```
Data/
├── Balance/                         the numeric files: one per identity
│   ├── Shared/
│   │   ├── Fighter.json             what every fighter starts from (movement feel, lives, ult charge)
│   │   ├── FoeLevels.json           the 8-level table, unlock levels, day → level, evolution
│   │   ├── FoeMix.json              a world's default foe mix by world code (v0.17.9: KH crab 50, seagull 0, soul 50)
│   │   ├── Statuses.json            the hazard statuses' own numbers (v0.20.2: Toxic's cap and what it costs its body)
│   │   ├── Story.json               what every story starts from (v0.22.0: what the ship gives — the gentlest story's numbers;
│   │   │                            v0.22.5: its bosses' part of their wish to attack, `bosses.aggression`; 2026-12-14: a shelter's
│   │   │                            Blessing, `blessing` — the campfire's fire spirits, the sharpenings, the stamina it asks for —,
│   │   │                            a hub's chest, `hub.chestShare`, and the ship's whetstone and anvil, `ship.sharpens`, `ship.sharpenTakesTheDay`)
│   │   └── BossAggression.json      a boss's wish to attack (v0.22.5, FOES.gdd §8.4b): the node's and the day's parts, the dial
│   ├── Stories/                     Friendship · Adventure · Tribulation · Catastrophe · Annihilation (v0.22.0; a run's difficulty, `NODES.gdd` §11:
│   │                                each lists what it takes away from Shared/Story, or from the story before it)
│   ├── Obstacles/                   HauntedVine · HauntedTree (v0.17.8; not foes: `KingdomOfHorror.gdd` §5) · LavaDragon (v0.17.28; a map mechanism, §5.7)
│   │                                · HauntedBush · HauntedBriar · HauntedGreatVine (2026-12-13; the vine's family by height, §5.2a: each
│   │                                `basedOn` the vine's, read through its type; a vine's length decides which file it reads)
│   ├── Liquids/                     Lava (v0.17.29; `Liquids.gdd` §3: sim · flood · still · look; a second liquid is a second file) · Water · Swamp · Acid (v0.20.1)
│   ├── Hazards/                     Tsunami (2026-12-13; `Gameplay.gdd` §A.6.1: wave · event · storm; `TsunamiNumbers`, `BalanceRegistry.Hazards`)
│   ├── Protagonists/                Pomegraknight · Pixolotl · Cleopastar · PumpKing · SifuPangda
│   ├── Bosses/                      PumpKing (= the protagonist's file, patched) · the twelve zone-6 bosses
│   └── Foes/                        Crab · Seagull
└── Dictionary/                      the dictionary: one entry per identity
    ├── Protagonists/  Bosses/  Foes/  Items/  Realms/
```

- **File names** are readable PascalCase, without spaces: `SifuPangda.json`, `Ferryman.json`,
  `FanChensHeart.json`. The `id` inside is the id the game uses: `"Sifu Pangda"`, `"z6_ferryman"`,
  `"fanchens_heart"`.
- **Each registry row names its file** (`NumbersPath = "Bosses/Ferryman"`, and the same for the
  dictionary). The checks (§7) fail when a row has no file or a file has no row.
- **A story's file (v0.22.0)** is a difficulty's rules, and the model for any rule a later
  difficulty may change (the owner, 2026-12-13: "don't hard code those options"). `Shared/Story.json`
  holds the gentlest story's numbers under `ship` (`chestChoices`, `chestPicks`, `freeEnchants`,
  `chestPool`); a story's own file is `basedOn` it — or on the story before it — and lists only what
  it takes away (`Stories/Adventure.json`: `"ship": { "chestChoices": 1 }`). The typed class is
  `StoryNumbers` (`Scripts/Data/Numbers/Stories/`), the row `StoryTable`, the reader `RunState.ShipRules`.
  Since 2026-12-14 the shelters' rules are a story's too, in two more sections (`NODES.gdd` §5.0a–§5.5):
  `blessing` (`staminaNeeded`, `fireSpirits`, `fireSpiritHealShare`, `fireSpiritExcessPerMaxHp`,
  `sharpenAtk`, `sharpenDef`; `RunState.BlessingRules`) and `hub` (`chestShare`; `RunState.HubRules`);
  `GameStartCheck` patches a story's file in memory and holds the game to follow it with no code.
  A new rule is a new key in the shared file, its property and its reader: no story's code changes.
  Even the picker's words come from the numbers (`StoryTable.ShipLine`). There is no dictionary
  entry for a story (it is not one of the dictionary's five kinds).

## 3. The numeric file

**Format: standard JSON.** No comments and no trailing commas. Use UTF-8, 2-space indent and
camelCase keys.

Why JSON and not a Godot `.tres`, a C# table, YAML or CSV:
- It reads and diffs well on GitHub and on a phone.
- You can edit it without the Godot editor.
- It is parsed strictly in C# (`System.Text.Json`) and by any Python tool.
- The project already loads JSON from `res://` (the maps, `PageKit`).
- CSV would put every foe in one sheet; the owner asked for a file per identity.

**Notes for people.** Any key that starts with `_` is a note: the game strips it before reading.
Every file starts with `"_about"`, one line saying what the file is and which GDD owns it. Use
`"_note"` beside a number only when it tells a tuner something the key cannot. The owner's own
words, with a date, are the best note.

```json
{
  "_about": "Boss PumpKing: PumpKing's kit with the changes below (PumpKing.gdd, Boss). Values not listed come from Protagonists/PumpKing.json.",
  "id": "PumpKing",
  "kind": "boss",
  "basedOn": "Protagonists/PumpKing",
  "skill1": { "cooldownSec": 10, "_note": "the owner, 2026-12-03: \"Make it 10s\"" },
  "boss":  { "baseHp": 600, "damageScale": 0.6, "knockbackTaken": 0.4, "stunTaken": 0.25 }
}
```

**Units go in the key's suffix.** Never pixels, never render frames.

| Suffix | Unit | Suffix | Unit |
|--------|------|--------|------|
| `Sec` | seconds | `Deg` | degrees |
| `M` | metres | `Share` | a fraction, 0–1 |
| `Mps` | metres per second | `Mult` | a multiplier, 1 = unchanged |
| `Mps2` | metres per second² | `Per…` | a rate (`chargePerDamage`) |

- **No suffix** means HP points (HP, damage, healing: before defence, and for foes at level 1) or
  a count.
- **Booleans** are switches.
- **Enums** are camelCase strings (`"respawnMode": "full"`, `"shiftScope": "side"`).
- **Arrays** are tables: per-stack values, per-level rows.
- A kit's own concept keeps its own word (Pixolotl's tape `frames`).

**Sections.** A fighter's file (protagonist or boss) has a fixed set of sections, so every tool can
walk any fighter:

| Section | What |
|---------|------|
| `body` | the fighter: `hp`, `moveSpeedMps`, `maxJumps`, … (merged over `Shared/Fighter.json`) |
| `magazine` | the basic-attack magazine (today's `CharacterAmmoDef`) |
| `ba` | the basic attack (`ControlAction.Attack`) |
| `skill1` / `skill2` / `ult` | `ControlAction.Skill1` (the Shift key) / `Skill2` (E) / `Ult` (Q): the section follows the action, not the key |
| `arrival` | the Tab arrival (`OnSwitchedIn`) |
| `passive` | anything always on (optional) |
| `shots` | projectiles and objects more than one section uses, by name: `seed`, `head`, `star` (optional) |
| `statuses` | statuses the kit applies: `burn`, `trap` (optional) |
| `boss`, `brain` | bosses only: the `BossTable` numbers, and the brain's thresholds |

- Inside a section, nest by part: `"skill1": { "cooldownSec": 8, "spin": { … }, "seeds": { … } }`.
- A foe's file has `body`, `sight`, `skill1`, `skill2` (the crab's spawn and jump; the gull's poop
  and dash) and any parts it needs. When a skill unlocks is `Shared/FoeLevels.json`'s, not the
  foe's. *One exception (v0.17.9, the lead's ruling): the soul's `sight.fromLevel`, the level its chase starts at, is
  its own number, because the owner may move it (`KingdomOfHorror.gdd` §3).*

**Inheritance: `basedOn`.** A file may name one other file. The loader deep-merges this file over
that one:
- Objects merge key by key.
- Numbers, strings, booleans and arrays replace.
- `id` and `kind` are this file's.

Chains are allowed, without cycles, up to three deep:
- Every protagonist is `basedOn: "Shared/Fighter"`.
- Boss PumpKing is `basedOn: "Protagonists/PumpKing"`. Its file lists only what differs, plus its
  `boss` and `brain`.

This mirrors the code: `BossPumpKing : PumpKing` reads `BossPumpKingNumbers : PumpKingNumbers`.
A zone-6 boss with its own kit has no `basedOn` beyond `Shared/Fighter`.

## 4. Reading the numbers

**The C# shape** of each file is a class in `Scripts/Data/Numbers/<Kind>/<Id>Numbers.cs`: pure C#,
no Godot types. It is the schema, documented with XML comments on each property (what it does,
the GDD section).
- Properties, never fields (System.Text.Json ignores fields: KNOWLEDGE v0.6.7).
- Every property is `required`.
- Nested section classes.
- A subclass for a boss.
- Shared pieces are shared types: `BodyNumbers`, `MagazineNumbers`, `BossBlock`.
- The existing `PixolotlDef` and `SifuPangdaDef` become `PixolotlNumbers` and `SifuPangdaNumbers`
  when they move.

**The loader:** `Fableland.Data.Balance`, in the Domain Data layer.

```csharp
T Load<T>(string path)          // "Protagonists/Pixolotl": basedOn resolved, notes stripped, strict, cached
JsonObject Raw(string path)     // the same merged tree, untyped: for the dictionary and the checks
void Forget()                   // drop the cache, so the next Load re-reads (debug reload; the tuning overlay later)
```

- It reads `res://Data/Balance/<path>.json` through a one-line text reader in Foundation
  (`FileAccess.GetFileAsString`), so the Data layer touches no node types.
- **Strict reading:**
  - an unknown key fails (`JsonUnmappedMemberHandling.Disallow`), so a typo can't vanish;
  - a missing key fails (`required`), so nothing silently becomes 0;
  - the wrong type fails (`10.5` into an int).
- A failure throws, naming the file and the key path. The game must not start a fight on
  half-read numbers; the checks catch it first.

**Kits read through an instance, never a static.**
- `CharacterController` gets `protected virtual string NumbersPath` and loads the fighter's numbers
  once at `_Ready`. Each kit narrows the type (`protected PomegraknightNumbers N`).
- A boss subclass overrides `NumbersPath` (`"Bosses/PumpKing"`), and the same kit code plays the
  boss's numbers. This is the whole reason for the rule.
- A static accessor may stay for code with no fighter at hand (the tape's length, a check), but a
  kit's own behaviour never reads one.

**Units at the use site.** The numbers object holds metres and seconds; the code converts where it
uses them (`Units.Px(N.Body.MoveSpeedMps)`). The dictionary then shows metres, as designers think.

## 5. The dictionary entry

Same format rules as §3: standard JSON, `_` notes, camelCase.
`Data/Dictionary/<Kind>/<FileName>.json`, one per identity. The look is the owner's to design
later. The entry holds **everything a player could be told**. It never repeats a tuned number:
those come from the numbers source.

**Every entry:**

| Key | What |
|-----|------|
| `id`, `kind` | the registry id; `protagonist` · `boss` · `foe` · `item` · `realm` |
| `name` | display name |
| `altNames` | other names, e.g. the original-language name of a zone-6 boss (optional) |
| `epithet` | a short title (optional) |
| `summary` | one sentence |
| `description` | what it is and what it does; paragraphs separated by a blank line |
| `lore` | its story, from the GDDs (optional) |
| `status` | `inGame` · `prototype` (in the game, first-pass) · `designed` (a GDD has it, the game does not) |
| `numbers` | where its numbers come from: a numeric file (`"Protagonists/Pomegraknight"`), `"item:<id>"` or `"realm:<abbr>"` (that registry row, read as a tree), or `null` |
| `related` | `"<kind>/<id>"` links |
| `art` | `res://` paths to a portrait, an icon or a sprite, when they exist (optional) |
| `sources` | which GDD sections the words came from (for us; the viewer may hide them) |

**A protagonist adds:**

```json
"homeRealm": "VK",
"role": "…", "playstyle": "…",
"abilities": [
  { "slot": "ba", "input": "attack", "name": "…", "description": "…", "labels": [], "numbers": "ba" },
  { "slot": "skill1", "input": "skill1", "…": "…" },
  { "slot": "skill2", "input": "skill2", "…": "…" },
  { "slot": "ult",    "input": "ult",    "…": "…" },
  { "slot": "arrival", "input": "switch_protagonist", "…": "…" }
],
"boss": "PumpKing",
"signatureItems": ["pome_bravery", "pome_seed"]
```

- **`labels` are pictures (2026-12-04; Docs/Dictionary.gdd §3).** A protagonist's skill 1 and skill 2 each
  name their label, an SVG in black, greys and transparency only that the HUD shows on its slot; every other
  ability keeps `[]` until the owner asks for its label.
- **`input`** is the input action, not a key: the viewer asks the InputMap for the key, so
  rebinding never stales the dictionary.
- **`numbers`** on an ability names its section of the numeric file.
- **A placeholder ultimate** (Pomegraknight's Pome Grenade) says so in its description, and its
  status is `prototype`.

**The other kinds add:**

| Kind | Adds |
|------|------|
| Boss | `protagonist` (id or null) · `realm` · `role` (`realm`, `zone6Mini`, `zone6Final`) · `arena` · `phases` (`[{name, description}]`) · `abilities` (as above; `labels` allowed, empty) · `differences` (from its protagonist) · `reward` |
| Foe | `habitat` (realms, altitude) · `behaviour` · `abilities` (each with the level it unlocks at, read from `FoeLevels`) · `levels` (how it scales) |
| Item | `domain` · `tags` · `effect` · `howToGet` · `lifecycle` (cooldown, perishing, planting, in words) · `owner` (the protagonist whose signature it is) |
| Realm | `realmKind` (`world`, `zone6`, `subRealm`) · `abbr` · `colour` (hex) · `artMedium` (from `RealmStyleBible.md`) · `protagonist` · `boss` · `foes` · `laws` · `landscape` · `subRealms` |

**Numbers in words.** Prose never types a tuned number. Where a sentence needs one, it uses a
placeholder against the entry's numbers source, `{skill1.cooldownSec}`, which the viewer fills in
with its unit; otherwise the number is left to the numbers table. The check fails on a placeholder
that resolves to nothing.

**The voice.** Write for players:
- what it is, what it does, how it feels to play or to fight;
- no version history, no dev notes;
- the owner's names verbatim, in English.
- Lore comes from the GDDs. Where a GDD has none, write little, and list what you wrote in the
  hand-off for the owner to read.

**The viewer (placeholder look).** The main page's dictionary icon opens a plain reader:
- five tabs, a list, and a detail pane;
- every field, the abilities with their empty label rows, and the numbers as a tree with units;
- the default theme and no art; Esc returns.

It exists so the owner and QA can read the content in the game. Its look is the owner's to design.

## 6. Moving the numbers (a pure refactor)

1. **No number changes while it moves.** The file holds the value the game uses today:
   - a `.tscn` line beats the C# initializer, and a value set in `_Ready` beats both (Pixolotl's
     `MaxHP = 150` and Cleopastar's `180` are scene lines);
   - before moving a kit, dump its effective numbers with a `/Dev` probe that builds the scene and
     prints every number; after the move, the same probe prints the same.
   - A number the owner asked to change is changed in its own commit, after the move, and said so.
2. **One home.** Delete the old one: the `const`, the numeric `[Export]` (wiring exports stay),
   the `.tscn` line, the `CharacterTable` or `BossTable` field. Never two homes for one number.
3. **Instance reads** (§4). A boss subclass swaps the path, never the code.
4. **One identity per commit,** checks green after each.
5. **Metres in the file,** `Units.Px()` at the use site. A px export becomes its metre key.
6. **Names follow §3.** Keep each key one-to-one with what it replaces. Carry an old comment into a
   `_note` only when it tells a tuner something.
7. **What stays in code:** presentation and engineering numbers (§1). List them in the hand-off
   ("left in code: …, because …") so the lead can rule on the grey zone.

## 7. The checks

**`BalanceCheck`** (new, headless, `res://Scenes/Data/BalanceCheck.tscn`):
- Every registry row's numeric file exists and loads through its type.
- Every file under `Data/Balance` is used.
- `basedOn` chains resolve without cycles.
- Numbers are finite; cooldowns and durations are ≥ 0; shares are in [0, 1]; counts are ≥ 0;
  plus each type's own `Validate()`.
- It prints one line per identity: path, key count, and the values a tuner most often wants.
- A **lint** lists the numeric `const`s and `[Export]`s left in the kit, foe and boss folders. It
  only lists them, for the lead's review, and never fails, because presentation numbers stay.

**`DictionaryCheck`** (new, headless):
- Every identity in the registries has an entry, and every entry has an identity:
  - protagonists: the roster;
  - bosses: `BossTable`;
  - foes: the foe roster;
  - items: `ItemCatalog`;
  - realms: `WorldDef.Pool`, the zone-6 variants and the sub-realms.
- Required fields are filled.
- A protagonist's abilities cover `ba`, `skill1`, `skill2`, `ult` and `arrival`, each with a
  `labels` array.
- Numbers sources and placeholders resolve, and art paths exist.
- Given `-- --export <dir>`, it writes one resolved JSON of the whole dictionary (words and numbers)
  for the lead's review page. It writes nowhere else, never `user://`.

Both join the check list in `CLAUDE.md` and `40-QA.md` §2. Until every numeric file exists, the
dictionary check treats a missing numeric file as a warning; the lead flips it to an error when
v0.16 closes.

## 8. Who builds what (v0.16)

Sessions branch from the integrator branch, commit unversioned with a hand-off in
`Docs/_handoff/<name>.md`, and the lead lands each piece with a version bump. This is the v0.15
protocol.

1. **`data-core`**, a new session, starts now. It builds the base the kit sessions stand on:
   - the loader (§4), `Shared/Fighter.json` and `Shared/FoeLevels.json`;
   - `CharacterController` and `BaseFoe` reading `body` and `magazine` through `NumbersPath`;
   - a starter file for each of the five protagonists with `body` and `magazine` only (from
     `CharacterTable`'s magazines, the controller's exports, the scenes' `MaxHP` lines);
   - the foes (Crab, Seagull), Sifu Pangda's whole kit, `BalanceCheck`, and §2 of
     `30-DATA-AND-BALANCE.md` rewritten.

   Then, once round 3 has landed and the lead says so, the bosses:
   - every `BossTable` row's numbers into `Bosses/*.json`;
   - the twelve zone-6 bosses' kits (`Zone6BossFighter`, Ferryman, Asura, Māra and the rest);
   - Boss PumpKing's file with its `boss` block only.
2. **The kit sessions** start after round 3 and `data-core`'s first part have landed. Each adds its
   kit's sections to its starter file and makes its kit read them:
   - `pomo`: Pomegraknight;
   - `pixo-rewind`: Pixolotl;
   - `cleo`: Cleopastar;
   - `pumpking`: PumpKing, plus Boss PumpKing's patch and `brain`.

   They know their kits; a fresh session would have to learn 7,000 lines.
3. **`dictionary`**, a new session, starts now. Its words do not wait for the numbers. It builds:
   - `Docs/Dictionary.gdd` (the feature's GDD, from §5);
   - every entry: 5 protagonists, 13 bosses, 2 foes, 14 items, and the realms (8 worlds, the zone-6
     variants, the sub-realms);
   - the reader and resolver, `DictionaryCheck`, the placeholder viewer and the main page's icon;
   - the export for the review page.

   Its numbers sources are verified when the last numeric file lands.

The lead keeps `KNOWLEDGE.md`, `Migration.md`, `HANDOFF.md`, `CLAUDE.md` and the version trio:
one writer.

## 9. Later (not v0.16)

- The items' and realms' numbers as files of their own: `ItemCatalog` and the realm tables are
  already data apart from behaviour, still in C#.
- The tuning overlay of `30-DATA-AND-BALANCE.md` §4, on `Balance.Forget()`.
- Translation: text fields become `{ "en": …, "zh": … }`.
- The owner's skill-label vocabulary, and the dictionary's look.
