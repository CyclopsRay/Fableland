---
name: fableland-numbers-dictionary
description: "Fableland caveats on numeric files and the dictionary: Data/Balance (Balance.Load, a kit's N, NumbersPath, basedOn), moving a kit's numbers, boss files, BalanceCheck and the NumbersProbe, Data/Dictionary entries and _Templates, DictionaryLaw, Tools/dictionary/dictionary.py. Use before moving or adding a balance number or a dictionary entry."
---

# Numeric files and the dictionary: Fableland caveats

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

### A number that stops being whole, and a story's rule proved by patching its file — two caveats (v0.22.10, the `hub` agent of the `game-start` session: `Shared/Story.json`'s `blessing`, `hub`, `ship`)

- **A number that stops being whole: widen the reader, keep the int where a sheet holds one**
  (`fableland-numbers-dictionary` / `fableland-run-saves`). `EffectiveMaxHpPoints` became a float (a third of an
  overflow is rarely whole); `HydrateRun` takes a float; every caller compiled unchanged. The Testing sheet
  (`TestFighter.MaxHpPoints`) holds whole points, so a fight remembered from a run rounds what its spirits grew.
- **A story's rule is proved by patching its file in memory** (`fableland-numbers-dictionary`). `Balance.ReadText`
  can be wrapped and `Balance.Forget()` called: `CheckAStoryChangesTheNumbers` writes a story's file as a designer
  would and holds the game to follow it. Put both back in `finally`, and assert the files' own numbers are read
  again afterwards.

### A thing in the dictionary has a numeric file — one caveat (v0.17.28, the `kh-art` session: the dragon entered)

- **A map behaviour's balance numbers do not live in its object kind.** Symptom: the mechanism dragon could not be
  entered in the dictionary: an entry's numbers come from its numbers source (T60 §5), and the dragon's steps, clock
  and rest were parameters of the behaviour in `lava_dragon.object.json`. Rule: what a designer tunes (how often, how
  long, how much) is a numeric file under `Data/Balance/`, with a typed class and a registry row, from the day the
  thing is built; an object kind's behaviour entry holds only the measures of its ART (where its parts are, how big).
  A dictionary identity that is neither a scene nor a `HauntedObstacle` is named in `DictionaryRegistry.Mechanisms` by
  its object kind and its behaviour. Why: the older map behaviours (the bell, the springboard) keep their numbers in
  their kinds and none is in the dictionary; copying them put the dragon's numbers where the dictionary cannot read.

### The dictionary's law — four caveats (v0.17.2, the `dictionary` session, landed; the owner's v0.16 answers)
> Part of a mixed section: the rest of its caveats are in `fableland-godot-csharp`.

- **A template's own notes are not part of the shape it describes.** Symptom (caught before the first run): the
  Ability template starts with `_about`, like every file, and a tool that used it as an ability's shape would have added
  `"_about": ""` to every ability in every entry. Rule: a shape read from a template file drops the file's own
  `_about` (`DictionaryLaw.AbilityShape`, `dictionary.py ability_shape`). Why: a template is both a file under the law
  and the law itself.
- **A migration that adds a file after its passes over the others skips those passes for it.** Symptom: the boss crab,
  written by the migration after its art pass over the 46 files, came out with empty art; the law and the check were
  green, since empty art is lawful, and only its missing icon in the viewer's picture showed it. Rule: run every pass
  over the new file too, and list what is empty afterwards. Why: an empty value the law allows is not proof that
  nothing is missing.
- **One canonical form for a file that a tool writes and a check reads.** Rule: define it once and match it byte for
  byte. The dictionary's is Python's `json.dumps(…, indent=2, ensure_ascii=False)` plus a newline (it escapes only `"`,
  `\`, `\b\f\n\r\t` and `\u00xx` below 0x20; everything else is literal), and `DictionaryLaw.Canonical` writes the
  same. Why: a check that re-serialises with System.Text.Json differs on escapes and new lines, and fails files the
  tool calls clean.

### Boss PumpKing's numeric file — one caveat (v0.16.9, the `pumpking` session, step 2, landed)
- **A boss that patched its kit with overrides moves the patch into its file, not into its class.** `HeadsPerThrow`
  and `HeadSpreadDegrees` were virtuals the boss overrode with consts, and `SoulCooldown` was written in `BeginFight`;
  moved as they were, they would have kept a second home beside the file. Give the kit's literal its key in the
  protagonist's file, let the boss's file patch it, and have the kit read `N`. A row-wide multiplier
  (`boss.cooldownScale`) is applied as a scale on top of the file, never written back into a number. `basedOn` is the
  boss's override mechanism; class overrides of numbers would be invisible to the file.

### The bosses' numeric files — three caveats (v0.16.6, the `data-core` session, part 2, landed)
- **A boss row's numbers are its file's; `BossDef` reads them on every access.** A boss fight fails to start, or
  `BossTable.Validate` lists `res://Data/Balance/Bosses/…: …`, when a file is wrong. `BossTable` rows hold identity
  and wiring only; `BaseHp` … `DecisionSeconds` and `Ammo` read the row's file (`boss` block, `magazine`) through the
  loader's cache. Tune the file, never the row: one home per number, and the check and the dictionary read the same file.
- **A shot that sizes itself in `_Ready` is handed its numbers before `AddChild`.** Without it: a coin, wave, vajra or
  noose with no shape, or a NullReferenceException in its `_Ready`. The boss sets `Numbers` in the object initializer
  (`new ObolCoin { Numbers = N.Skill1.Coin }`); one placed alone falls back to its boss's file. (The gull's poop and
  Cleopastar's star are the same case.)
- **Old constant names on a boss kit are for checks only.** `Ferryman.RamTelegraph`, `Mara.ClawDamage` … are static
  properties reading the boss's file, kept because BossFightCheck reads them. Kit code reads its instance (`N`): a boss
  variant with another file would otherwise play the static's numbers.

### PumpKing's numeric file — two caveats (v0.16.4, the `pumpking` session, landed)
- **A kit that moves before its boss subclass keeps the members the subclass touches.** `BossPumpKing.BeginFight`
  writes `SoulCooldown` and `PumpInnerCD`, and its brain reads `SoulMoveSpeed` and `PrisonCastRangeM`; deleting
  them in the kit's move would have broken the boss. Keep them as members that read `N` (or that the boss sets)
  until the boss itself moves to its own file (step 2), then point the boss at its own `N`.
- **To print a kit's old exports before a move, build it bare.** `new PumpKing()` and `new PumpKingHead()` outside
  the tree carry their field initialisers, which are the effective values when the scene sets none, so the probe's
  before-half needs no scene and no table. Check the scene first: a `.tscn` line beats the initialiser (T60 §6).

### Cleopastar's numeric file — two caveats (v0.16.2, the `cleo` session, landed)
- **What a kit spawns needs its numbers before `AddChild`, and a fallback.** A star sizes its trigger, probe and
  volume in `_Ready`; numbers handed to it after `AddChild` (as `Init` arguments are) would come too late. The
  thrower sets `star.Numbers = N.Shots.Star` before `AddChild`, and the star's `Numbers` getter falls back to the
  identity's file, so a star a check places alone still has numbers. (`_Ready` runs inside `AddChild`; the gull's
  poop is the same case.)
- **`…Share` means [0, 1].** A const named `FeedAimShare = 1.5` cannot keep its name in a file: `BalanceRules` fails a
  share above 1. Name the key by what the number is (`…Mult`, here `feedAimCoreMult`).

### Moving a kit's numbers — four caveats (v0.16.1, the `pomo` session, landed: Pomegraknight's numeric file)
- **A field initializer is a home too.** `PomeSeed` had `_life = 6f` beside its `Lifetime = 6f` export: two homes
  for one number that would have split at the first tuning. When a number moves to the file, grep for its value as
  well as its name; set state from the numbers where it is born (`_Ready` for a node placed alone, `Init` for a
  thrown one).
- **A check that reads a kit's export keeps reading it through a view.** FeedbackCheck reads `SlashRange`,
  `TornadoHalfW/H` and `TornadoDuration` off her body. Keep a read-only property of the same name and unit that
  converts from `N`: the check is untouched and the file stays the one home. Grep `Scripts/**/Dev` and
  `Scripts/Presentation/Dev` for a kit's public names before deleting them.
- **A projectile that needs two parts of its thrower's file gets the whole file.** The seed needs `shots.seed` and,
  for the fire it lights, `statuses.firePatch`. Handing it the kit's numbers object keeps a boss of the kit throwing
  its own; a seed placed alone reads the protagonist's file.
- **A drawing sized to a hitbox is derived, not copied.** The fire patch's sprite scale was a scene line equal to its
  width by coincidence; it is now computed from `halfWidthM` when the patch is lit, so a tuned width draws true.

### The numeric files — four caveats (v0.16.0, the `data-core` session, landed)
- **A numeric file is read strictly: one wrong key fails the whole file.** A fight refuses to start, or a check
  fails with `res://Data/Balance/<file>.json: body.hpp: …`. Every key of a numeric file must be a property of
  its type, every property must be in the file (after `basedOn`), numbers must match their types (no `10.5`
  into an int), enums are camelCase words, and there is no `null`. Fix the file or the type; never loosen the
  loader. A typo that vanished silently would become a 0 in a fight; the error names the file and the key path.
- **Renaming a kit class silently loses its protagonist file.** Until a kit overrides `NumbersPath`, its file is
  found by class name in `CharacterTable.Protagonists` (`KitClass`); a miss plays `Shared/Fighter`'s body (200 HP,
  10 m/s, two jumps, no magazine). Rename the row with the class; `BalanceCheck` fails when a roster scene's
  class reads another path than its row's.
- **A body's numbers land in `_Ready`, before `InitCharacter` / `InitFoe`.** A value set on a fighter or a foe
  before `AddChild` is gone after it. Write body numbers in the file, or set them after `AddChild`; a kit's
  `InitCharacter` still has the last word. A projectile whose `_Ready` needs its owner's numbers gets them
  before `AddChild` (the gull's poop).
- **Edit a numeric file as text or with Python, never through GDScript's `JSON.stringify`.** It writes `60.0`,
  which fails an int key. (And after adding a `.cs` file, run `--import` once and commit its `.cs.uid`.)
