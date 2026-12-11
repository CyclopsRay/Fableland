---
name: fableland-animation
description: "Fableland caveats on animation: AnimationPlayer clips, Tools/rika animator.py and addclip.py, build_foes.py, Rika clips in a fighter's scene (SpriteFit, AtlasTexture margins), stun, hurt and death clips, hand-written Animation tracks, AnimatedSprite2D. Use before adding or changing a clip or a sprite's animation, or when a clip plays wrong, jumps, slides or never plays."
---

# Animation: Fableland caveats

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
