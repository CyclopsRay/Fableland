---
name: fableland-kits-combat
description: "Fableland caveats on character kits and combat: CharacterController kits, HandleBA/HandleSkill, Controls, cooldowns, magazines, ult charge, HitInfo and TakeHit hit intake, i-frames and invincibility sources, statuses, projectiles against terrain, body swaps (Tab), RewindTimeline, and the playbook for porting a protagonist from Unity. Use before changing or adding a kit, a skill, a hit, a status or a projectile, or when a hit lands twice, never lands or shoves wrong."
---

# Kits and combat: Fableland caveats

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

- `references/bodies-and-skills.md`: Kit bodies and skills: rewind and time, control locks and the skill-state policy, body swaps, magazines and cooldown state, supports and one-way perches, projectiles against terrain, fields and membership.
- `references/hits-and-statuses.md`: Hits and statuses: hit intake and shoves, invincibility held by sources, statuses on invincible bodies, multi-hit blows, ult charge, hits from a kit's own shapes, hit radii.
- `references/migration-playbook.md`: Porting a protagonist from the Unity GloryOfFableland project: the playbook.
