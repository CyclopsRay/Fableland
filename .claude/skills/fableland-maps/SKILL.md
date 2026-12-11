---
name: fableland-maps
description: "Fableland caveats on combat maps: MapJson, MapDocument, PlacedTile and TilePlacement, CombatMapRuntime, MapVisualBuilder, far layers, parallax and backdrops, MapCollision and hazards, sealed maps, CombatMapCatalog and MapReadiness, tile sets and registries, Tools/realm_maps build scripts, MapContentCheck, the Kingdom of Horror maps and KhMapsCheck. Use before changing map data, loading, visuals, selection or a map tool, or when a map draws, collides or is dealt wrong."
---

# Combat maps: Fableland caveats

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

- `references/building-maps.md`: Building and dressing maps: the map kit and build scripts, the VK and Kingdom of Horror maps, layers, slopes, water beds, the reach check.
- `references/data-and-selection.md`: Map data and selection: MapDocument, placing and copying tiles, file identity, user://, tile sets and registries, the catalog, readiness and no-orphan checks, boss placement.
- `references/runtime-and-visuals.md`: The map at runtime: hazards, collision and sealing, far layers, parallax and backdrops, the playtest camera, sprite anchoring, atlases and autotiling.
