---
name: fableland-hud-ui
description: "Fableland caveats on the HUD and menus: Hud.tscn (the HP ring and the boss bar: HpGauge, BossBar; hearts; realm UI skins: UiSkin; skill slots and labels, portraits), the title page, the Testing screen, the save book, shelter panels, the dictionary viewer, Control layout, UI shortcuts, the debug overlay, BBCode. Use before changing a HUD element, a menu or a page, or when UI overlaps, swallows clicks or takes keys."
---

# The HUD and menus: Fableland caveats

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
