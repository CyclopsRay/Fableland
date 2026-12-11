---
name: fableland-godot-csharp
description: "Fableland caveats on Godot 4.7 and C# facts: node names, _Ready and AddChild order, freed nodes, C# events and signals, Area2D monitoring, _Draw order, hand-written .tscn (uid, load_steps), System.Text.Json, compiler errors (CS0108, CS0162, CS0266, CS0826), shadowing inherited members, autoloads. Use when writing engine-facing C# or a .tscn, or on a build error or engine behaviour that surprises you."
---

# Godot and C# facts: Fableland caveats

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

- `references/nodes-and-scenes.md`: The engine: node names, _Ready and AddChild order, freed nodes, Area2D monitoring, drawing, .tscn files, import settings, autoloads, Godot 4.7 facts.
- `references/csharp-and-build.md`: C# and the build: compiler errors, shadowing inherited names, System.Text.Json, JSON numbers, LINQ, out arguments, hot paths.
