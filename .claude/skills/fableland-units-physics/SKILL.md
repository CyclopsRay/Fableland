---
name: fableland-units-physics
description: "Fableland caveats on units and body physics: Units.cs (64 px/m, ViewZoom, Units.Px/ViewPx), collision layers, the intentVel/externalVel movement model, SoftVolume and swimming (water, currents, drag, sinking), jumps, coyote time, slopes, floor snap, rolling and bouncing bodies such as PumpKing's head. Use before changing movement, gravity, jumps, slopes, water or a body's collision, or when a body falls through, sticks, floats or jumps wrong."
---

# Units and body physics: Fableland caveats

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
