# Fableland — Studio Instructions (Overview)

This folder is the **operating manual** for building Fableland. One person wears every
hat, so these docs are written as if each department were a separate team — because in
practice they are: *you-the-designer* hands work to *you-the-engineer*, who hands it to
*you-the-tester*. The documents are the interfaces between those hats. When a hat is
confused, the fix is almost always "update the doc the previous hat should have written."

| File | Department | One-line charter |
|------|-----------|------------------|
| `00-OVERVIEW.md` | Studio | The game, the roadmap, the golden rules, the change workflow |
| `10-DESIGN.md` | Game Design | GDD process, content-addition checklists, balance philosophy, TBD registry |
| `20-ENGINEERING.md` | Engineering | Architecture, core patterns, feature-addition recipes, data-driven rules |
| `30-DATA-AND-BALANCE.md` | Data & Balance | Where every tunable number lives, the modifier stack, runtime tuning |
| `40-QA.md` | QA / Testing | The testing pyramid, bug workflow, regression checklists, determinism tests |
| `50-ART-AUDIO.md` | Art, Animation & Audio | Placeholder policy, animation pipeline, sprite specs, audio plan |
| `60-PRODUCTION.md` | Production | Versioning, branching, milestones, definition-of-done, scope control |
| `70-MERCHANDISING.md` | Marketing & Merch | IP strategy, brand kit, community beats, merch pipeline |

Two sibling collections complete the manual:
- **`Docs/Tech/`** (`T00-INDEX.md` …) — the senior-developer rulebook: module
  dependency law, contracts, extensibility patterns, per-feature implementation
  blueprints, and performance budgets. `20-ENGINEERING.md` says what the architecture
  is; the T-docs say how to keep it healthy as it grows.
- **`Docs/IDEAS.md`** — the design idea ledger (explicitly non-canon): characters,
  worlds, items, and modes waiting to graduate into GDDs via the change workflow.

---

## 1. What Fableland is

A **2.5D arena-fighter roguelike** (Godot 4.7 / .NET C#). Every run: fused storybook
worlds form a disc-shaped overworld; the player crosses it toward the central **VOID**
while a 45-day clock devours the map from the rim inward, then fights the dark leader
at the core. A run has three hearts: a fall in a fight costs one and returns the player to the map as they stood before
it; the last heart's fall ends the run (v0.22.12, `NODES.gdd` §2.2). Runs are fully **seeded** — an 8-char seed reproduces
the entire map.

Think of the game as **three stacked layers**, each with its own GDD:

```
RUN layer      — the overworld: zones, nodes, edges, days, stamina, VOID  → MapGDD.md
NODE layer     — what happens inside a node: missions, shelters, ? events → NODES.gdd
COMBAT layer   — the arena: characters, foes, items, hazards              → character GDDs,
                                                                            FOES.gdd, ITEMS.gdd
```

Two independent difficulty axes multiply (FOES.gdd §1): the **node level** (1–6, chosen
by the player on the map) sets objective complexity; the **foe level** (1–8, set purely
by the elapsed day) sets enemy stats/skills. This is the game's central tension knob —
protect it in every design and code decision.

## 2. Current state and roadmap

**As of v0.22.13 (2026-12-14).** `Migration.md` §0 has every version; `HANDOFF.md` §0 is where a new
session starts. The first roadmap (v0.4 foes, v0.5 node content, v0.6 wonder items) shipped long ago.

Built:
- **Combat:** five protagonists with full kits (Pomegraknight, Cleopastar, Pixolotl, PumpKing, Sifu
  Pangda), foes on the 8-level scale, the missions, wonder items, statuses, and the boss-fight system:
  sixteen bosses in the dictionary, four of them their world's own hero (BOSS PumpKing, the Kingdom of
  Horror's; BOSS Pomegraknight, the Vanilla Kingdom's, v0.19.0; BOSS Pixolotl, the Forgotten's, v0.19.3;
  BOSS Cleopastar, Starland's, v0.21.4),
  made by one rule (`FOES.gdd` §8.2);
  since v0.19.1 a boss in a hero's body is 1.5 × its size, since v0.19.2 every boss runs at 0.8 of its
  kit's pace, and the HUD is the owner's sketch (`HUD.gdd`: a boss bar at the top middle, the HP ring round the portrait, hearts, realm skins).
- **Run:** the seeded overworld of seven worlds (five per run, the Vanilla Kingdom first), shelters and
  recruits, plantations and altars, `?` events, zone 6 and the VOID, the sub-realms (the Black Prison,
  the Duat, Avīci), three save slots and the save book, the title page, the Testing sandbox (the
  title's Practice icon since v0.22.0, and TEST under DEBUG). Since v0.22.0 a run **tells a story** — its
  difficulty, picked before the kingdom, its rules numbers in a file — and **starts aboard a ship**: the
  player chooses a level-1 town to land at, and the ship is a shelter with a sea chest, an altar and the
  team board (`NODES.gdd` §11). **A save never holds a fight** and every load opens on the map (§7.5).
- **Worlds:** two are at the current art standard (concept, object kit, maps composed from it): the
  Vanilla Kingdom (ten maps) and the Kingdom of Horror (five trap maps around lava machines; liquids).
  Starland, The Deserted, Palace of LOOING, Banboo Maze and The Forgotten play on their first tile-set
  maps, without an object kit or a feature of their own.
- **Liquids (v0.18, v0.20; `Liquids.gdd`):** lava, water, swamp water and acid are numeric files on one
  shared surface (pools with waves and rings, streams of particles); acid gives Toxic, the third stack
  status; a map's water volumes can be drawn as a liquid; the sea behind the Vanilla Kingdom's maps is
  drawn by a shader (the generated sea); the Liquid Lab (`Scenes/Liquids/LiquidLab.tscn`) shows them all.
- **The foreground (v0.21; `Art/RealmStyleBible.md` §2.9, `MapCreation.gdd` §1.3):** under a map's walking
  line the ground shows its face, drawn by the game on solid ground only (the strand with its wave, the
  quay over one sheet of water with its basin, the city's bridge, terrace walls, the meadow), with figures
  before it; wherever a body can go under the line the map keeps its cut-away view. On all ten Vanilla
  Kingdom maps; other realms get theirs the same way.
- **Data and tools:** every balance number in `Data/Balance`, the dictionary in `Data/Dictionary`; the
  map editor with placed objects (format 4); the art pipeline (GPT Image, Tripo, Rika); 40 headless checks.

Next — the 2026-12-11 project review's order; the owner sets the real one:
1. **v0.19, realm bosses:** each world's own hero as its boss, one at a time. The owner's rule is settled
   ("Yes, as proposed", 2026-12-11: three times the hero's HP, 0.6 of its damage, PumpKing's poise and
   ring, one notch on its signature; `FOES.gdd` §8.2). BOSS Pomegraknight is built (v0.19.0, §8.3b),
   BOSS Pixolotl (v0.19.3, §8.3c) and BOSS Cleopastar (v0.21.4, §8.3d; the owner's "Do Pixolotl next, then
   Cleopastar"). BOSS Sifu Pangda waits for his rework (the owner, 2026-12-13: "that character needs rework");
   PumpKing stands in where a world has no hero's boss yet, the Banboo Maze among them.
2. **The other five worlds to the current standard,** one at a time: a feature of the world's own (as the
   trap is the Kingdom of Horror's), a concept, an object kit, its maps composed from the kit.
3. **The Kingdom of Horror played and tuned:** its lava machines' numbers are first guesses
   (`Data/Balance/Obstacles/`).

Later: heroes for The Deserted and Palace of LOOING; the tsunami (`Realms.gdd` §14); `Docs/IDEAS.md`.

Rule of thumb for ordering: **each milestone must be playable and testable on its own**
before the next starts (the same vertical-slice discipline that produced prototype 0).

## 3. The golden rules (cross-department invariants)

These override convenience. Every department doc assumes them.

1. **GDD first.** No mechanic exists in code that isn't written in a GDD, and no number
   in a GDD is contradicted by code. When they drift, fixing the drift is a bug-priority
   task. Every GDD keeps a **Decisions log** (see the existing ones — keep the format).
2. **Determinism.** All gameplay randomness flows through `DetRandom` seeded from the
   run seed. Never `System.Random` or Godot's global RNG for anything that affects a
   run. This is what makes bugs reproducible and balance testable.
3. **Data-driven numbers.** Any value a designer might want to change — stats, slots,
   caps, cooldowns, probabilities, schedules — is a *looked-up datum*, never a literal
   in logic, and never a constant when the design says it can be modified in-game
   (party cap, held slots, gravity, move speed are all modifiable by items!). See
   `30-DATA-AND-BALANCE.md`.
4. **Units are derived.** 64 px/m (shown at 32: the camera rests at zoom 0.5), a 1 m map grid, 2 m player, 8 m/1 s jump ⇒ g = 4096 px/s². Everything
   comes from `Units.cs`. GDDs speak meters/seconds; code converts once, at the edge.
5. **Versioning trio.** Every commit bumps the patch and keeps `Scripts/Foundation/GameVersion.cs`,
   root `VERSION`, and the HUD `VersionLabel` in sync. Minor version = GDD milestone.
6. **Every bug becomes a caveat.** After fixing any bug, add symptom → rule → why, tagged
   with the version, to its topic skill (`.claude/skills/fableland-*/`, listed at the end of
   `KNOWLEDGE.md`). Read `KNOWLEDGE.md` before writing code, and the topic skills your task
   touches. Together they are the studio's institutional memory — the thing a real team
   would carry in senior engineers' heads.
7. **Aggregatable modifiers, keyed by source.** Buffs/debuffs/defense/damage multipliers
   are dictionaries keyed by source string that sum — never a single float that gets
   overwritten (the existing `DamageDealtMultiplier` / `_defenseBonuses` pattern).
   The **single-timer stackable-buff** model is the universal pattern for stacking
   buffs: one timer per buff instance, not per stack.

## 4. The change workflow (any feature, any size)

```
1. DESIGN      Write/update the GDD section. Numbers go in tables. Record the decision
               and its "why" in the Decisions log. Mark unknowns TBD explicitly.
2. DATA        Add/adjust the entries in the data tables (30-DATA-AND-BALANCE.md).
3. ENGINEER    Implement against the pattern recipes (20-ENGINEERING.md). Read
               KNOWLEDGE.md and the area's topic skills first. Scene + script
               changes stay in lockstep.
4. VERIFY      Static checks always; real build + headless tests when a toolchain is
               available; play the affected loop with a fixed seed (40-QA.md).
5. RECORD      Bug found? Fix → a caveat in its topic skill. Design changed during
               implementation? Back-propagate to the GDD before committing.
6. SHIP        Bump version trio, changelog line in Migration.md §0, commit.
```

Never skip step 1 for "small" mechanics and never skip step 5 for "obvious" fixes —
those two shortcuts are how solo projects rot.

## 5. Advice from the architect (things I want you to know)

- **Your GDDs are unusually good.** They have numbers, decisions logs, and integration
  tables. The single biggest risk is *not keeping them true* as code evolves. Budget
  10 minutes of doc-sync into every task; it repays itself within weeks.
- **The seed is a superpower.** Determinism gives you free repro for bugs, free A/B for
  balance, and (later) free marketing (daily-seed challenges). Guard it jealously —
  one stray `GD.Randf()` in a gameplay path silently poisons all three.
- **Beware the flagged scope bombs.** The GDDs already flag them: boss-as-protagonist
  (every LV4 boss = a boss kit **plus** a player kit — since v0.10.11 the boss kit *is* the
  player kit on the other side, so what remains per boss is a table row, a rule list and an
  arena), Pixolotl's day-rewind undo scope,
  ?-node event content, plantation. Treat each as a milestone, not a task.
- **Playable beats complete.** Prototype 0 worked because it cut everything except the
  loop. Apply the same knife to each milestone: v0.5.0 needs *one* mission type fully
  fun before all five exist.
- **When you're stuck between hats, write it down as a handoff.** "Design hasn't
  specified X" → add a TBD to the registry (10-DESIGN.md §6) and pick the safest
  default, noting it in the Decisions log. Don't stall; don't silently invent.
- **Merchandising starts now, cheaply.** Every character GDD already contains poster
  and sprite-sheet prompts. Keep generating and archiving key art as characters land —
  a launch-ready press kit is a byproduct, not a project.
