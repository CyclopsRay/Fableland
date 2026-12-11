---
name: fableland-run-saves
description: "Fableland caveats on runs, saves and items: RunState and the run flow (days, BeginAdventure, ReturnToMap, EndDay, zone 6 and the VOID), saves, seeds and user://, shelters and recruits, items (ItemRuntime, Possession, HoldItem), Blessings, the Testing sandbox, debug overrides. Use before changing the run flow, a save, an item, a shelter or Testing, or when a run, a save or an item misbehaves."
---

# Runs, saves and items: Fableland caveats

Bugs this project has already hit here, and the rules they taught (symptom, rule, why), moved word
for word from `KNOWLEDGE.md` in v0.18.2, newest first. Read the file below that matches your task before you change this area.

- Fableland's own rules (`CLAUDE.md`, the always-read core in `KNOWLEDGE.md`, `Docs/Tech/`) win over
  the general gamedev skills where they differ.
- A citation such as "KNOWLEDGE v0.12.25" elsewhere in the repo names a caveat by its version tag:
  `grep -rn 'v0.12.25' .claude/skills/`.
- After a bug fix in this area, add its caveat here: a `###` section tagged with the version, at the
  top of the matching file (newest first).
- A section whose caveats span topics was split; the line under its title names the skills that
  hold the rest.

## Files

- `references/run-flow-and-saves.md`: The run flow and saves: RunState, scene changes, BeginAdventure, the day's summary, zone 6, seeds, save slots and user://, the map graph across loads.
- `references/items-shelters-and-testing.md`: Items, shelters and Testing: ItemRuntime, Possession, HoldItem, Blessings, shelter exits, team snapshots, the Testing sandbox, debug overrides.
