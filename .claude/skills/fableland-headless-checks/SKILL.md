---
name: fableland-headless-checks
description: "Fableland caveats on writing headless checks and probes: the x8 speed-up, physics ticks versus process frames, waiting for a state instead of ticks, VirtualPad taps, premises, mutation runs, flaky timing, what a check proves. Use before writing or changing a check scene or probe (BossFightCheck, RunWalkCheck, FeedbackCheck and the rest), or when a check is flaky, passes for the wrong reason or a mutant survives."
---

# Writing headless checks: Fableland caveats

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

- `references/timing.md`: Time in a check: physics ticks and process frames under the x8 speed-up, a fixed frame pace (`--fixed-fps`) to find what follows the pace, the frames' clock and frame edges, a boss's tell on her own clock, VirtualPad taps and holds, real-time limits, flaky waits, measuring physics.
- `references/premises-and-proof.md`: What a check proves: premises read from the state, mutation runs, lookups that must also say none, restored sources, probes that start in the wrong place.
