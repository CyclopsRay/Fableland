# Hand-off: `dictionary` (v0.16), stopped at the usage limit

**State:** Phase A has barely started. The 5-hour usage limit ran out right after I read T60.
- **Done:** `Docs/Dictionary.gdd`, the feature's GDD (from T60 §5 and §7, with the owner's open
  questions).
- **Not done:** everything else in Phase A. There are no entries and no code, no checks have run,
  and `--import` has not run in this worktree yet.

Branch `claude/v016-dictionary-6da165` (worktree `.claude/worktrees/v016-dictionary-6da165`), from
v0.15.13 `81833d8`. Commits are unversioned.

## What is left in Phase A, in order

1. **Entries**, `Data/Dictionary/<Kind>/<FileName>.json` (T60 §5):
   - 5 protagonists, 13 bosses (`BossTable`), Crab and Seagull, every `ItemCatalog` item (T60 says
     14);
   - the realms: 8 worlds (`WorldDef.Pool`), the zone-6 variants (`Zone6Table`) and the sub-realms
     (`RealmTable`).

   Rules:
   - every protagonist ability has `"labels": []`, and Pome Grenade is `prototype`;
   - no typed numbers: use `{section.key}` placeholders;
   - `designed` only where a GDD gives a concrete design;
   - list every lore line written beyond the GDDs in this file.

   Sources:
   - the GDDs: `Docs/Pomegraknight.gdd`, `Pixolotl.gdd`, `Cleopastar.gdd`, `PumpKing.gdd`,
     `Sifu Pangda.gdd`, `FOES.gdd` §8, `ITEMS.gdd`, `Realms.gdd`, `MapGDD.md`, `Zone6.gdd`,
     `Mara.gdd`, `MainPage.gdd` §5, and `Docs/Art/RealmStyleBible.md` for the art media.
   - The four v0.15 kits' truth is newer than their GDDs: `Docs/_handoff/lead/v015_round2.md`,
     `v015_round3.md` (in flight), and the "what changed" parts of
     `Docs/_handoff/{pomo,pixo,pixo-rewind,cleo,pumpking}.md`.
   - Where a GDD and the code disagree, the code wins; note it here.
2. **The reader** (Domain Data, pure C#) and **the numbers resolver**:
   - `item:<id>` and `realm:<abbr>` read the registry row as a tree;
   - numeric files go through `Balance.Raw(path)` behind a small seam until data-core's loader is
     merged;
   - a missing file is a warning.
3. **The viewer**, placeholder look (`Dictionary.gdd` §5): opened from the main page's dictionary
   icon in place of its "not built yet" note.
4. **`DictionaryCheck`** (T60 §7), headless, with `-- --export <dir>`.
5. **Checks**, with Godot headless under a scratch HOME (`--import` once first):
   - `dotnet build Fableland.csproj`;
   - DictionaryCheck, `res://Scenes/Testing/TestingCheck.tscn` and `res://Scenes/Run/RunWalkCheck.tscn`.
6. **This file:** the entry list, the lore written, GDD/code disagreements, KNOWLEDGE caveat texts,
   the check results, and two or three screenshots in `Docs/_handoff/dictionary/`.

Phase B is unchanged from the brief: once data-core's loader and round 3 land, merge the
integrator branch, wire the real loader, re-read the round-3 kit facts, and make missing numbers
errors for identities that have files.

## For whoever resumes

- Read T60 whole, then this file.
- Before writing code, search `KNOWLEDGE.md` for UI, JSON and check caveats. Known already: use
  properties, never fields, with System.Text.Json (v0.6.7).
