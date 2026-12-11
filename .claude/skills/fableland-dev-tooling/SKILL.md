---
name: fableland-dev-tooling
description: "Fableland caveats on dev tooling: launching Godot (arm64, never from Anaconda's python), --import and the import cache, .cs.uid files, worktrees, branches and version numbers, merges and conflict markers, hand-offs, captures and windowed runs (open --stdout, --fixed-fps, a scratch HOME), macOS shell quirks. Use before running Godot from a script, capturing, merging or bumping a version, or when a run hangs, a build is stale or a merge goes wrong."
---

# Dev tooling: Fableland caveats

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

- `references/caveats.md`: All of this topic's caveats.
