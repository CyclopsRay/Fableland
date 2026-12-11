---
name: fableland-realm-art
description: "Fableland caveats on the art pipeline: Tripo Studio pages, GPT Image through the OpenAI API, the Rika service, prompts, keying and cutting sheets (aikit, kh_kit, vk_castle, build_kits), realm and tile art rules, house style, mugshots, dressing greyboxes, API keys in .secrets/. Use before generating, cutting, keying or placing art, or when a picture comes back wrong, haloed or off-style."
---

# The art pipeline: Fableland caveats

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

- `references/generation-services.md`: Making pictures: Tripo Studio pages, GPT Image through the API, the Rika service and its prompts, a settled look fed as pictures, API keys, the harvest script.
- `references/cutting-and-keying.md`: Cutting and keying: painted kits, Tripo sheets into layer pieces, expression sheets, key colours, coded guides for terrain.
- `references/realm-art-rules.md`: Art rules for realms and maps: landmarks painted whole, haunted plants, dressing a greybox, repeats, ground, light and contrast, shadows, slopes, soft volumes, canvases.
