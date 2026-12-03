# data-core — hand-off (v0.16 part 1)

Session `data-core`, branch `claude/v016-data-core-de2c7c`, cut from v0.15.13 `81833d8`.
Every commit is **unversioned**: the lead lands them with the bump. Round 3 (v0.15.14 PumpKing,
v0.15.15 Cleopastar) touches none of the files below; the merge should be clean. Rerun the probe
and the checks after it anyway (§5).

## 1. What landed

| Commit | What |
|--------|------|
| loader | `Fableland.Data.Balance`, `BalanceRules`, the shared types, `Shared/FoeLevels.json` behind `FoeStats`, Foundation's `ResText`, the numbers probe |
| fighters | `Shared/Fighter.json`; `CharacterController` plays `body` + `magazine` from `NumbersPath`; five protagonist starter files; `CharacterTable` names the files |
| crab | `Foes/Crab.json`; `BaseFoe.NumbersPath` plays a foe's `body` |
| seagull | `Foes/Seagull.json`, the poop's numbers with it |
| sifu | Sifu Pangda's whole kit: `SifuPangdaDef` → `SifuPangdaNumbers` + his file, read through his instance |
| check | `BalanceCheck` + `BalanceRegistry` |
| tsunami | its fallback damping reads `Shared/Fighter` (was a copy) |
| docs | `30-DATA-AND-BALANCE.md` §2 rewritten, §1/§5 references; this hand-off |

Files: `Data/Balance/Shared/{Fighter,FoeLevels}.json`,
`Data/Balance/Protagonists/{Pomegraknight,PumpKing,Cleopastar,Pixolotl,SifuPangda}.json`,
`Data/Balance/Foes/{Crab,Seagull}.json`.

## 2. The API

**The loader** (`Scripts/Data/Balance.cs`, Domain Data, pure C#; the text arrives through
Foundation's `ResText.Read`, i.e. `FileAccess.GetFileAsString`):

```csharp
T          Balance.Load<T>(string path)                    // "Protagonists/Pixolotl": basedOn resolved, notes stripped, strict, cached
T          Balance.Section<T>(string path, string section) // one top-level section, as strictly (what a base class reads)
bool       Balance.HasSection(string path, string section)
JsonObject Balance.Raw(string path)                        // the merged tree, a copy: for the dictionary and the checks
void       Balance.Forget()                                // drop the cache
bool       Balance.Exists(string path);  string Balance.FileOf(string path)
Func<string,string> Balance.ReadText                       // swappable source (the check's self-tests use it)
```

- Strict: camelCase, `JsonUnmappedMemberHandling.Disallow`, `required` members, `10.5` into an
  int fails, enums are camelCase words (a number fails), **a `null` anywhere fails**, comments and
  trailing commas fail, a key written twice fails.
- `_` keys are stripped at any depth (inside arrays' objects too).
- `basedOn`: objects merge key by key, anything else replaces, `id`/`kind` are never inherited,
  at most 3 files in a chain, no cycles.
- A failure throws `BalanceException`: `res://Data/Balance/<path>.json: <key.path>: <problem>`
  (`.File`, `.KeyPath`).
- `BalanceRules.Problems(tree)`: finite; `…Sec`, `…Mult`, rates (`…Per…`) and unsuffixed ≥ 0;
  `…Share` in [0, 1]. `IValidated.Validate()`: a type's own rules.
- `BalanceRegistry.All`: every file with its type, kind and id (shared + `CharacterTable.Protagonists`
  + `BalanceRegistry.Foes`); `BalanceRegistry.Load(entry)` reads through a run-time type.

**Types** (`Scripts/Data/Numbers/…`, namespace `Fableland.Data`): `BalanceFile` (id, kind),
`BodyNumbers`, `MagazineNumbers` (`ToAmmoDef(id)`), `SharedFighterNumbers`, `FighterNumbers`
(body + magazine: every protagonist's base type), `FoeLevelsNumbers`, `FoeBodyNumbers`,
`FoeNumbers`, `CrabNumbers`, `SeagullNumbers`, `SifuPangdaNumbers`, `NoNumbers` (an empty section).

**The bodies:**
- `CharacterController`: `protected virtual string NumbersPath` — default: the file
  `CharacterTable.RowOfKit(GetType().Name)` names, else `Shared/Fighter` (a zone-6 boss, Boss
  PumpKing, a test body). `public BodyNumbers Body`. `_Ready` plays `body` (and `magazine` when the
  file has one) **before** `InitCharacter`, so a kit's own lines still win. The numeric `[Export]`s
  are gone (MaxHP, MaxLives, MoveSpeed, MaxJumps, JumpCooldown, CoyoteTime, the accelerations,
  frictions, damping, MaxUltCharge, the two charge rates); they are plain fields now (runtime
  state). `JumpVelocity`/`Gravity` stay exports: `Units`' model. `DefaultMaxUltCharge` is a static
  property reading `Shared/Fighter`.
- `BaseFoe`: `protected virtual string NumbersPath` (null = no file: `DestroyObjective` keeps the
  field defaults) plays `body` (`FoeBodyNumbers`) before `InitFoe`.
- `CharacterTable.Protagonists`: `ProtagonistNumbersRow(Id, KitClass, NumbersPath, NumbersType)`;
  `RowOf(id)`, `RowOfKit(class)`, `RowOfPath(path)`; `TryGetAmmo(id, out def)` keeps its
  signature and reads the file's `magazine` (the ammo dictionary is gone).
- `FoeStats` keeps its API (`ForLevel`, `HasAggro`, `HasImprovedSight`, `HasSkill1/2`,
  `LevelForDay`, `DifficultyName`) and reads `Shared/FoeLevels.json`; new: `TopLevel`, `Evolution`.

## 3. Recipe for a kit session (pomo, pixo-rewind, cleo, pumpking)

Sifu Pangda is the worked example: `Scripts/Protagonists/SifuPangda/SifuPangda.cs`,
`Scripts/Data/Numbers/Protagonists/SifuPangdaNumbers.cs`, `Data/Balance/Protagonists/SifuPangda.json`.

1. **Before you move anything**, run the probe and keep its output:
   `HOME=<scratch> Godot --headless --path . res://Scenes/Dev/NumbersProbe.tscn > before.txt`.
   Add your kit's lines to `NumbersProbe.KitLines()` first, under the old names, from the old
   source (your `…Def` / consts), so `before.txt` has them.
2. **Your type**: `Scripts/Data/Numbers/Protagonists/<Kit>Numbers.cs`,
   `public class <Kit>Numbers : FighterNumbers` (not sealed: your boss extends it) with
   `public const string Path = "Protagonists/<Kit>";`, one `required` property per section
   (`Ba`, `Skill1`, `Skill2`, `Ult`, `Arrival`, optional `Passive`, `Shots`, `Statuses`), nested
   classes per part, properties only, an XML comment on each, and
   `public override IEnumerable<string> Validate()` (call `base.Validate()` first). A section with
   no numbers yet is `NoNumbers` and `{}` in the file.
3. **Your file**: add the sections to your starter file (keep `basedOn`, `body`, `magazine`). Keys
   in metres and seconds with the T60 §3 suffixes, one key per old number, the effective value.
   `"_note"` only for what the key can't say. Edit JSON as text or with Python, never through
   GDScript's `JSON.stringify` (it writes `60.0`, which fails an int: KNOWLEDGE).
4. **Your kit**:
   ```csharp
   protected override string NumbersPath => <Kit>Numbers.Path;
   protected virtual <Kit>Numbers ReadNumbers() => Balance.Load<<Kit>Numbers>(NumbersPath);
   private <Kit>Numbers _numbers;
   protected <Kit>Numbers N => _numbers ??= ReadNumbers();   // lazy: the HUD may ask a cooldown before _Ready
   ```
   Replace every number with `N.<Section>.<Part>.<Key>`, converting at the use site
   (`Units.Px(N.Skill1.RangeM)`). Delete from `InitCharacter` the lines that set the body
   (`SetBaseMaxHP`, `MoveSpeed =`, `MaxJumps =`) and `ConfigureAmmo(...)`: the base already played
   them from your file. A projectile gets its part handed to it (`Init(…, N.Shots.Seed)` or a
   property set before `AddChild` when its `_Ready` needs it: the gull's poop).
5. **One home**: delete the const, the numeric `[Export]`, the `.tscn` line, the `CharacterTable`
   field (`CharacterTable.Pixolotl` for pixo-rewind). Presentation and engineering numbers stay
   (T60 §1); list them in your hand-off.
6. **The registry row**: in `CharacterTable.Protagonists` set your row's type to
   `typeof(<Kit>Numbers)` (Sifu: `new("Sifu Pangda", "SifuPangda", SifuPangdaNumbers.Path, typeof(SifuPangdaNumbers))`).
7. **A boss of your kit** (pumpking): `Data/Balance/Bosses/<Kit>.json` already holds its `boss`
   block and `magazine` (part 2, §10). Add `"basedOn": "Protagonists/<Kit>"`, only what differs,
   and `brain`; `public class Boss<Kit>Numbers : <Kit>Numbers` with `required BossBlock Boss` and its
   `Brain`; in the boss class `protected override string NumbersPath => BossTable.<Kit>.NumbersPath;`
   and `protected override <Kit>Numbers ReadNumbers() => Balance.Load<Boss<Kit>Numbers>(NumbersPath);`;
   and set the row's `NumbersType = typeof(Boss<Kit>Numbers)` in `BossTable`.
8. **After**: map your new keys back onto the old names in `KitLines()` (see Sifu's), run the probe
   again and `diff before.txt after.txt`: identical, or only added lines you read against the
   literals you replaced. Then `dotnet build`, `BalanceCheck`, your kit's own check, and the
   boss/run/testing checks. One identity per commit.

## 4. Decisions T60 did not make (the lead rules)

1. **API beyond T60's three methods:** `Section<T>`, `HasSection`, `Exists`, `FileOf`, the swappable
   `ReadText`. `Section` lets a base class read `body`/`magazine` whatever else a kit's file holds,
   and lets `TryGetAmmo` read a magazine with no body at hand.
2. **The default `NumbersPath` is looked up by kit class name** in `CharacterTable.Protagonists`,
   so the four v0.15 kits read their starter files without an edit. A kit says it outright when it
   migrates. `BalanceCheck` fails if a roster scene's class reads another path than its row's (a
   renamed class would otherwise fall back to `Shared/Fighter` silently).
3. **A body with no file plays `Shared/Fighter`** (zone-6 bosses, Boss PumpKing) and configures
   its own magazine; identical to before (the probe prints all four boss scenes).
4. **`null` is refused** anywhere in a numeric file: write a number, a word, a switch or a section.
5. **Empty `ult` and `arrival` for Sifu** (`NoNumbers`, `{}` with a `_note`): every protagonist
   file then has the five ability sections the dictionary's `numbers` names.
6. **`BaseFoe`'s field defaults stay** as the defaults of a foe-shaped body with no file
   (`DestroyObjective` relies on burn 14/s and damping 37.5 m/s²). Crab and Seagull read none of
   them. `DestroyObjective` and `DdCreature` got no file (not identities; no plumbing needed one).
7. **There was no foe roster**: `BalanceRegistry.Foes` is it (id, class, scene, file, type), for
   the check and the dictionary. `BossCrab` (a placeholder boss in `Missions/`) inherits the crab's
   file and keeps its own ×8 / ×2 / 11.875 m/s / 0.35 s / 0.8 s in code: part 2's question.
8. **Section names for Sifu's two stances**: each ability section has `fuhu` and `heli` parts.
9. **Key names** are one-to-one with the old fields but say what they are
   (`ChiDamageConversion` → `passive.chi.shieldPerDamageDealt`, `CombatInactivityGrace` →
   `decayAfterSec`, `DrinkShieldAt` → `shieldAtSec`, the gull's `/ 3f` → `flight.turnAccelDivisor`).
   The magazine keeps `baseAttackIntervalSec`.
10. **Sifu's Falling Crane box centre** is now `impactHeightM × 0.5` (0.5 m today, was a literal
    `0.5`), so the hit follows its height the way the debug range draws it. No value changed.
11. The gull's poop gets its numbers (`PoopProjectile.Numbers`) **before** `AddChild`, since its
    `_Ready` seeds its life; a poop placed alone (BossFightCheck's tape stage) reads the gull's file.

## 5. Checks (on the final code, `bafcd51`; Godot 4.7 .NET headless, a scratch HOME each)

- `dotnet build Fableland.csproj`: 0 errors.
- `NumbersProbe` before (on `81833d8`) vs after: **identical**, line for line (335 lines: nine
  fighter scenes — the five protagonists, BossPumpKing, Ferryman, AsuraWrath, Mara — CrabFoe,
  SeagullFoe, BossCrab, the poop, `FoeStats` for levels 0–9 and days −1…50, `EvolveHp`, the five
  magazines, Sifu's 47 numbers). Eight added lines print the crab's and the gull's former inline
  literals from their files; each matches the literal its commit replaced.
- `BalanceCheck`: OK (91 checks, 9 files). Lint: 187 numeric consts + 91 numeric `[Export]`s in 40
  files (biggest: `CleoSun.cs` 29, `Pomegraknight.cs` 3 + 33 exports, `BlackPrison.cs` 22,
  `BossPumpKing.cs` 18, `Mara.cs` 17); Sifu has one (the walk animation's threshold), the foes three
  (`FoeHusk`, `BaseFoe.Rewind`, the poop's `FallGravity`).
- Required: `BossFightCheck` OK (473 checks, 13 bosses), `RunWalkCheck` OK (2163 checks, 8
  worlds), `TestingCheck` OK (90 checks). No foe or Sifu probe existed (`Scenes/**/Dev`); the numbers
  probe covers both.
- Also green, since they build bodies whose numbers moved: `PomeCheck` (27), `CleopastarCheck` (68),
  `PixolotlKitCheck` (68, her 7 m/s), `FlowCheck` (100, run HP hydration), `Zone6Check` (qinggong's
  coyote time and jump cooldown), `RealmCheck` (44), `RecruitShelterCheck` (418), `FeedbackCheck`
  (246), `MapContentCheck` (3419, the physics probe reads the body's accelerations).
- **Load-sensitive, not this change:** with fourteen Godot checks running at once, `BossFightCheck`
  failed two timing stages ("the tape: wound back 0.57 s out of its hover, the star must be in its
  flight again"; "boss ult: in a second of nothing his ring rose 10.6; it fills 10 a second"). Run
  alone, as before and after, it is green (473). Run the boss check on its own.

## 6. Left in code (for the lead's ruling on the grey zone)

- **Units' model:** `CharacterController.JumpVelocity`/`Gravity`, foes' `Gravity`, the poop's
  `FallGravity`; a fighter's `HitRadius` (0.45 × the player's height, KNOWLEDGE v0.1.5).
- **Collision geometry:** the crab's `FootOffset` (half its 44 px shape) and `UseGravity` (a gull flies).
- **Universal status rules** both bases share: OnFire +20 % damage and ×1.2 speed, Frozen +30
  defence and ×0.8 speed, the burn number's 0.5 s pop. Not an identity's; a `Shared/Statuses`
  file is a later candidate.
- **Presentation:** Sifu's `ShakeCamera` amounts and walk-animation threshold, the gull's facing
  epsilon, sight colours, the evolution flash.
- **Rules, not numbers:** the gull's poop drops from level 1 (its basic attack), a baby crab never spawns.
- **Test fixtures:** `SoftVolume`'s self-test `TestAirAccel`/`TestAirFriction` (59.375 / 21.875
  m/s²): its expected results are computed from them, so they stay the test's own.
- **Not yet moved (other sessions):** the four v0.15 kits' sections, `CharacterTable.Pixolotl`,
  Boss PumpKing's kit patch and brain; `DestroyObjective` (not an identity). Part 2's are in §10.
- **Noticed:** `SeagullFoe`'s class comment says "no contact damage", but it deals it (`contact.deals`
  is true, as the code always had; its `ContactAllowed` note depends on it). Kept; the comment is stale.

## 7. KNOWLEDGE caveats (text for the lead)

```
### A numeric file is read strictly: one wrong key fails the whole file (v0.16, data-core)
- Symptom: a fight refuses to start, or a check fails with `res://Data/Balance/<file>.json: body.hpp: …`.
- Rule: every key of a numeric file must be a property of its type, every property must be in the
  file (after basedOn), numbers must match their types (no 10.5 into an int), enums are camelCase
  words, and there is no null. Fix the file or the type; never loosen the loader.
- Why: a typo that vanishes silently becomes a 0 in a fight (T60 §4). The error names the file and
  the key path; BalanceCheck finds it first.

### Renaming a kit class silently loses its protagonist file (v0.16, data-core)
- Symptom: a protagonist plays 200 HP at 10 m/s with two jumps (Shared/Fighter's body), or has no
  magazine.
- Rule: until a kit overrides NumbersPath, its file is found by class name in
  CharacterTable.Protagonists (KitClass). Rename the row with the class; BalanceCheck fails when a
  roster scene's class reads another path than its row's.
- Why: the base finds the four v0.15 kits' files without editing them.

### A body's numbers land in _Ready, before InitCharacter / InitFoe (v0.16, data-core)
- Symptom: a value set on a fighter or a foe before AddChild is gone after it.
- Rule: write body numbers in the file, or after AddChild; a kit's InitCharacter still has the last
  word. A projectile whose _Ready needs its owner's numbers gets them before AddChild (the poop).
- Why: CharacterController and BaseFoe play the file's body at the top of _Ready.

### New C# files need an import before you commit (.uid) — (known; the data files made seven)
- Rule: after adding a .cs file run `Godot --headless --path . --import` once and commit the new
  `.cs.uid` beside it.
```

## 8. For CLAUDE.md and 40-QA.md §2 (the lead's files)

Add to the check list: "for numeric files (`Data/Balance`), a kit's numbers or a body's
`NumbersPath`, also the balance check, `res://Scenes/Data/BalanceCheck.tscn`, and the numbers probe
before and after a move, `res://Scenes/Dev/NumbersProbe.tscn`".

## 9. Part 2 — the bosses (done: §10)

## 10. Part 2 (v0.16): the bosses

Merged v0.16.0 `404a180` first (round 3 in). Commits, unversioned, one identity each:

| Commit | What |
|--------|------|
| rows | every `BossTable` row's numbers → `Data/Balance/Bosses/*.json` (13), read through `BossDef` |
| boss crab | `Bosses/BossCrab.json`, `basedOn: "Foes/Crab"` (the §4.7 ruling) |
| Ferryman | his kit → `Bosses/Ferryman.json`, his coin with it |
| Asura | its kit → `Bosses/Asura.json`, its fire wave and vajra with it |
| Māra | his kit and the realms' powers → `Bosses/Mara.json`, his noose and hooks with it |
| docs | this section, `30-DATA-AND-BALANCE.md` §2 and §5's BossTable line |

### What moved

- **`BossTable`**: a row keeps identity and wiring (id, names, world, scene, role, variant,
  concept, signature, held item) and names its file (`NumbersPath`, `NumbersType`). `BossDef`'s
  API is unchanged: `BaseHp`, `DamageScale`, `KnockbackTaken`, `StunTaken`, `CooldownScale`,
  `UltRingPerSecond`, `UltRingPerDamage`, `DecisionSeconds` read the file's `boss` block
  (`BossDef.Numbers`), and `Ammo` its `magazine`, through the loader's cache (`Section<T>`, so any
  file type works). `BossTable.Validate` lists a file that fails to read; `BossTable.RowOfPath`.
- **The `boss` block** (`BossBlock`): `baseHp`, `damageScale`, `knockbackTaken`, `stunTaken` (T60's
  example names), `cooldownScale`, `ultRingPerSec`, `ultRingPerDamage`, `decisionSec`.
- **Boss PumpKing** (`Bosses/PumpKing.json`): his `boss` block **and his `magazine`** (BossTable's
  `Ammo` is a row number, read by `BossPumpKing.AmmoDefinition`). Type: the minimal `BossNumbers`
  (boss + magazine). For **pumpking**:
  - add `"basedOn": "Protagonists/PumpKing"`, the kit's patch and `brain` to the file; keep its
    `magazine` (it patches the protagonist's, same values today);
  - set the row's `NumbersType = typeof(BossPumpKingNumbers)` in `BossTable.PumpKing`
    (`Scripts/Data/BossTable.cs`; BalanceCheck loads the file through it);
  - override `NumbersPath` in `BossPumpKing` (`=> BossTable.PumpKing.NumbersPath`): until then his
    body plays `Shared/Fighter`, and his kit's `InitCharacter` sets the rest, as before.
- **The nine stand-ins** (Weigher, Meng Po, Xolotl, Stingy Jack, the Unwritten, Preta, the Boar,
  the Fallen Deva, Ox-Head and Horse-Face): `BossNumbers` files, their own `boss` block and
  `magazine`, starting from Boss PumpKing's first pass (900 HP for the two final bosses). They field
  Boss PumpKing's scene, whose kit reads `BossTable.PumpKing.Ammo`, so **a stand-in's magazine is not
  played** until its own kit exists (as before: the rows' copies were unused too).
- **The three kits of their own** (`FerrymanNumbers`, `AsuraNumbers`, `MaraNumbers`, all
  `: BossFighterNumbers` = a fighter's file + `boss`): `basedOn: "Shared/Fighter"`, `body`
  (one jump; Māra 3 m/s and none), `magazine`, `boss`, the kit's sections and `brain`.
  `Zone6BossFighter.NumbersPath => Row.NumbersPath`; its `InitCharacter` (MaxJumps, ConfigureAmmo)
  is gone, the base plays them. Sections: Ferryman `ba` Oar Sweep, `skill1` Obol Toss (+ `coin`),
  `skill2` Undertow, `skill3` Skiff Ram (his phase-2 move; its cue is `s3`); Asura `ba` Six-Arm
  Flurry, `skill1` Wrath Fire (+ `wave`), `skill2` Vajra Throw (+ `vajra`), `passive` Rising Wrath;
  Māra `ba` Claw Rake, `skill1` Noose of Craving (+ `noose`), `skill2` Hand of the Wheel, `realms`
  (`gods`, `asuras`, `hungryGhosts`, `hell`, `animals`: what each realm does to him, Mara.gdd §5).
  Māra's Wrath Fire is now his own numbers (it started as copies of the Asura's).
- **Their shots** get their numbers from their boss before `AddChild` (`ObolCoin.Numbers`,
  `WrathFireWave.Numbers`, `Vajra.Numbers`, `MaraNoose.Numbers`, `ChainHook.Numbers`); one placed
  alone (BossFightCheck's tape stages) reads its boss's file. `MaraStrike.Init` takes the garland's
  tick.
- **Old names for checks:** BossFightCheck (and Māra's shots) read about 25 kit constants by name,
  so each kit keeps those names as **static properties reading its file** (Ferryman 4, Asura 4,
  Māra 16) — "a check has no boss at hand" (T60 §4). The kit's own code reads `N`, never them.
  BossFightCheck.cs is untouched (pumpking works in it).
- **Former literals now in the files** (each printed by the probe and read against the literal it
  replaced): 14 of the Ferryman's, 12 of the Asura's, 27 of Māra's — hand offsets, knocks, hit boxes,
  wall graces, the brains' distance shares and rule retries, the garland's 0.25 s tick.
- **The boss crab** (`BossCrabNumbers : CrabNumbers`, now unsealed): `basedOn: "Foes/Crab"`, patching
  `body.contact` (11.875 m/s, 0.35 s) and `sight.intervalSec` (0.8 s), with `boss: { hpMult: 8,
  sizeMult: 2 }`. `CrabFoe` reads through `protected virtual ReadNumbers()` and `protected N`.
  Registered in `BalanceRegistry.FoeBosses` (it is no BossTable row).
- **BalanceCheck** now covers 23 files: every boss row's file loads through its row's type, each
  zone-6 kit scene reads its row's file (and not as `BossNumbers`), the boss crab's scene reads its.

### What stayed in code, and why

- **The Wheel of Becoming** (`WheelTable`, the field's hub 11 m / radius 5 m / swallow 2.4 m, the
  offering bowl's box): the fight's signature mechanic, a realm table (T60 §9).
- **Boss PumpKing's kit and brain numbers** (`BossPumpKing.cs`, 18 consts): the pumpking session's.
- **Shapes and tolerances inside Māra's strikes and images**: a strike's 0.35 s linger (its picture),
  the column tolerance 0.5 m and the garland's 0.6 m feet window, the image's 2 × 3.75 m box and
  1.4 m hit radius, Māra's own 1.4 m hit radius (a hurt circle, like a fighter's `HitRadius`). Grey
  zone: candidates for a `hitbox` part later.
- **Geometry and engineering**: the knock slopes (−0.35), the Obol's 45° throw and its 0.05 gravity
  floor (the ballistic solve), the noose's 0.1 m floor gap, `SurfaceUnder`'s 0.5 / 40 m ray, his
  gaze (`Brow`) and tell points (drawing), `BossBrain`'s 0.125 s step.

### Caveats (text for KNOWLEDGE.md)

```
### A boss row's numbers are its file's; BossDef reads them on every access (v0.16, data-core)
- Symptom: a boss fight fails to start, or BossTable.Validate lists "res://Data/Balance/Bosses/…: …".
- Rule: BossTable rows hold identity and wiring only; BaseHp … DecisionSeconds and Ammo read the row's
  file (boss block, magazine) through the loader's cache. Tune the file, never the row.
- Why: one home per number (T60 §6); the check and the dictionary read the same file.

### A shot that sizes itself in _Ready is handed its numbers before AddChild (v0.16, data-core)
- Symptom: a coin, wave, vajra or noose with no shape, or a NullReferenceException in its _Ready.
- Rule: the boss sets `Numbers` in the object initializer (`new ObolCoin { Numbers = N.Skill1.Coin }`)
  before AddChild; one placed alone falls back to its boss's file. Same rule as the seagull's poop.
- Why: _Ready runs inside AddChild, before Init.

### Old constant names on a boss kit are for checks only (v0.16, data-core)
- Rule: `Ferryman.RamTelegraph`, `Mara.ClawDamage`… are static properties reading the boss's file,
  kept because BossFightCheck reads them. Kit code reads its instance (`N`): a boss variant with
  another file would play the static's numbers otherwise.
```

### Checks (part 2, on `fdb8c7c`)

- `dotnet build`: 0 errors.
- `NumbersProbe`: a new baseline before part 2 (576 lines: the part-1 lines, all 13 boss rows'
  numbers, 116 zone-6 kit constants by old name, sorted). After every commit: **identical**, plus
  53 lines for the former literals (14 + 12 + 27).
- `BalanceCheck`: OK (169 checks, 23 files); the lint is down to 154 consts and 91 [Export]s in 33
  files.
- `BossFightCheck` (alone): OK (492 checks, 13 bosses) — also run alone after the Ferryman and the
  Asura moved, OK. `Zone6Check`: OK (115 checks; Māra's wheel, his HP from his row). `RunWalkCheck`:
  OK (2163 checks, 8 worlds; every boss's HP and damage by day from its file). `TestingCheck`: OK
  (90 checks).
