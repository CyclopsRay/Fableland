"""The v0.18.2 split of KNOWLEDGE.md: its caveats into topic skills, its Conventions into the core.

Reads the old file (`git show cd3e497:KNOWLEDGE.md`, or --source) and `topic_map.tsv`, and writes
`.claude/skills/fableland-*/` and the new `KNOWLEDGE.md`. Every caveat moves word for word: a whole
section is copied line for line; a section whose bullets went to several skills keeps its title in
each part, with one added line naming the skills that hold the rest. `check_split.py` proves it.

This ran once. The skills are the source now: run it again only with --force, on a tree where no
caveat has been added since, or it overwrites them.

    /opt/homebrew/bin/python3 Tools/knowledge/split_knowledge.py [--source FILE] [--force]
"""
import argparse, json, os, subprocess, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from knparse import sections, split_body, caveat_region  # noqa: E402

SOURCE_REV = "cd3e497"
VERSION = "v0.18.2"
NOTE = "> Part of a mixed section: the rest of its caveats are in {}."

# skill: (title, description, table line for the core, {file inside the skill: what it holds})
SKILLS = {
 "fableland-units-physics": ("Units and body physics",
  "Fableland caveats on units and body physics: Units.cs (64 px/m, ViewZoom, Units.Px/ViewPx), collision layers, the intentVel/externalVel movement model, SoftVolume and swimming (water, currents, drag, sinking), jumps, coyote time, slopes, floor snap, rolling and bouncing bodies such as PumpKing's head. Use before changing movement, gravity, jumps, slopes, water or a body's collision, or when a body falls through, sticks, floats or jumps wrong.",
  "Units.cs and scale, collision layers, the movement model, soft volumes and swimming, jumps and coyote time, slopes and floor snap, rolling and bouncing bodies",
  {"references/caveats.md": "All of this topic's caveats."}),
 "fableland-kits-combat": ("Kits and combat",
  "Fableland caveats on character kits and combat: CharacterController kits, HandleBA/HandleSkill, Controls, cooldowns, magazines, ult charge, HitInfo and TakeHit hit intake, i-frames and invincibility sources, statuses, projectiles against terrain, body swaps (Tab), RewindTimeline, and the playbook for porting a protagonist from Unity. Use before changing or adding a kit, a skill, a hit, a status or a projectile, or when a hit lands twice, never lands or shoves wrong.",
  "kits and Controls, skills, cooldowns and magazines, ult charge, hit intake, invincibility, statuses, projectiles and terrain, body swaps, rewind, the protagonist migration playbook",
  {"references/bodies-and-skills.md": "Kit bodies and skills: rewind and time, control locks and the skill-state policy, body swaps, magazines and cooldown state, supports and one-way perches, projectiles against terrain, fields and membership.",
   "references/hits-and-statuses.md": "Hits and statuses: hit intake and shoves, invincibility held by sources, statuses on invincible bodies, multi-hit blows, ult charge, hits from a kit's own shapes, hit radii.",
   "references/migration-playbook.md": "Porting a protagonist from the Unity GloryOfFableland project: the playbook."}),
 "fableland-foes-bosses": ("Foes and bosses",
  "Fableland caveats on foes and bosses: BaseFoe (crab, seagull, soul), FoeSpawner and its kinds, waves and missions, aggro and sight, husks; bosses as BossX : X with BossBrain, BossSenses, VirtualPad, boss arenas and perches. Use before changing a foe, the spawner, a mission, a boss brain or a boss fight, or when a foe or boss acts, aims or spawns wrong.",
  "BaseFoe and the spawner, waves and missions, aggro and sight, husks; bosses, BossBrain, BossSenses, VirtualPad, boss arenas",
  {"SKILL.md": None}),
 "fableland-sub-realms": ("Sub-realms",
  "Fableland caveats on sub-realms: the Black Prison and the Duat Gate, RealmInstance, RealmSpace, RealmView, realm membership, projection and ratio, realm cameras and windows. Use before changing a sub-realm or anything that crosses into one, or when a body, camera or effect shows up in the wrong realm.",
  "the Black Prison and the Duat Gate: realm instances, spaces and views, membership, projection, realm cameras",
  {"SKILL.md": None}),
 "fableland-feedback-vfx-audio": ("Feedback, VFX and audio",
  "Fableland caveats on feedback, VFX and audio: CueBus, FeelDirector, HitStopClock and hit-stop, BodyFlash tints, the i-frame blink, VfxDirector and VfxPen, CPUParticles pools, screen shake, audio voices and memory budgets. Use before changing how a hit, a skill or a death is shown or heard, or when a cue, flash, particle or sound misfires.",
  "the cue bus, the feel director, hit-stop, body tints, VFX and particle pools, screen shake, audio voices and budgets",
  {"references/caveats.md": "All of this topic's caveats."}),
 "fableland-animation": ("Animation",
  "Fableland caveats on animation: AnimationPlayer clips, Tools/rika animator.py and addclip.py, build_foes.py, Rika clips in a fighter's scene (SpriteFit, AtlasTexture margins), stun, hurt and death clips, hand-written Animation tracks, AnimatedSprite2D. Use before adding or changing a clip or a sprite's animation, or when a clip plays wrong, jumps, slides or never plays.",
  "AnimationPlayer clips, the Rika clip tools, sprite fitting, stun, hurt and death clips, hand-written tracks",
  {"references/caveats.md": "All of this topic's caveats."}),
 "fableland-maps": ("Combat maps",
  "Fableland caveats on combat maps: MapJson, MapDocument, PlacedTile and TilePlacement, CombatMapRuntime, MapVisualBuilder, far layers, parallax and backdrops, MapCollision and hazards, sealed maps, CombatMapCatalog and MapReadiness, tile sets and registries, Tools/realm_maps build scripts, MapContentCheck, the Kingdom of Horror maps and KhMapsCheck. Use before changing map data, loading, visuals, selection or a map tool, or when a map draws, collides or is dealt wrong.",
  "combat-map data and selection, the map at runtime (hazards, sealing, far layers, parallax), building and dressing maps",
  {"references/building-maps.md": "Building and dressing maps: the map kit and build scripts, the VK and Kingdom of Horror maps, layers, slopes, water beds, the reach check.",
   "references/data-and-selection.md": "Map data and selection: MapDocument, placing and copying tiles, file identity, user://, tile sets and registries, the catalog, readiness and no-orphan checks, boss placement.",
   "references/runtime-and-visuals.md": "The map at runtime: hazards, collision and sealing, far layers, parallax and backdrops, the playtest camera, sprite anchoring, atlases and autotiling."}),
 "fableland-map-editor-objects": ("Map editor and map objects",
  "Fableland caveats on the map editor and map objects: MapEditor (grid, MapBrowser, playtest, effect painter, object library, undo), map objects format 4 (PlacedObject, ObjectKindRegistry, ColliderTags, MapObjectPhysics, CopyMotion, behaviours), rule zones and RuleResolver, the Kingdom of Horror's obstacles (vines, haunted trees, HauntedObstacle). Use before changing the editor, an object kind, a rule zone or an obstacle.",
  "the map editor, map objects (format 4), rule zones, the Kingdom of Horror's obstacles",
  {"references/caveats.md": "All of this topic's caveats."}),
 "fableland-liquids-shaders": ("Liquids and shaders",
  "Fableland caveats on liquids and shaders: LiquidWorld particles, pools, basins and sources (the Lava Dragon's pour), WaterFx, canvas_item and screen-reading shaders, shader compile checks, the VOID look, ViewportTexture readback. Use before changing a liquid, a basin, a source or any shader, or when a liquid leaks, a pool will not form or a shader draws wrong.",
  "particle liquids, pools, basins and sources, water effects, shaders",
  {"SKILL.md": None}),
 "fableland-overworld": ("The overworld map",
  "Fableland caveats on the overworld map: MapGenerator, MapGraph, DetRandom streams, the Map scene's views (schematic, atlas, torn pages: OverworldPageView, PaperCut), roads and bridges, zone 6 geometry. Use before changing map generation or how the overworld is drawn, or when a seed gives a different world or a page draws wrong.",
  "map generation, the map graph, DetRandom, the overworld's views and torn pages, roads and bridges",
  {"SKILL.md": None}),
 "fableland-realm-art": ("The art pipeline",
  "Fableland caveats on the art pipeline: Tripo Studio pages, GPT Image through the OpenAI API, the Rika service, prompts, keying and cutting sheets (aikit, kh_kit, vk_castle, build_kits), realm and tile art rules, house style, mugshots, dressing greyboxes, API keys in .secrets/. Use before generating, cutting, keying or placing art, or when a picture comes back wrong, haloed or off-style.",
  "Tripo, GPT Image and Rika; cutting and keying sheets; art rules for realms and maps",
  {"references/generation-services.md": "Making pictures: Tripo Studio pages, GPT Image through the API, the Rika service and its prompts, a settled look fed as pictures, API keys, the harvest script.",
   "references/cutting-and-keying.md": "Cutting and keying: painted kits, Tripo sheets into layer pieces, expression sheets, key colours, coded guides for terrain.",
   "references/realm-art-rules.md": "Art rules for realms and maps: landmarks painted whole, haunted plants, dressing a greybox, repeats, ground, light and contrast, shadows, slopes, soft volumes, canvases."}),
 "fableland-run-saves": ("Runs, saves and items",
  "Fableland caveats on runs, saves and items: RunState and the run flow (days, BeginAdventure, ReturnToMap, EndDay, zone 6 and the VOID), saves, seeds and user://, shelters and recruits, items (ItemRuntime, Possession, HoldItem), Blessings, the Testing sandbox, debug overrides. Use before changing the run flow, a save, an item, a shelter or Testing, or when a run, a save or an item misbehaves.",
  "RunState and the run flow, saves and seeds, shelters and recruits, items and Blessings, the Testing sandbox, debug overrides",
  {"references/run-flow-and-saves.md": "The run flow and saves: RunState, scene changes, BeginAdventure, the day's summary, zone 6, seeds, save slots and user://, the map graph across loads.",
   "references/items-shelters-and-testing.md": "Items, shelters and Testing: ItemRuntime, Possession, HoldItem, Blessings, shelter exits, team snapshots, the Testing sandbox, debug overrides."}),
 "fableland-numbers-dictionary": ("Numeric files and the dictionary",
  "Fableland caveats on numeric files and the dictionary: Data/Balance (Balance.Load, a kit's N, NumbersPath, basedOn), moving a kit's numbers, boss files, BalanceCheck and the NumbersProbe, Data/Dictionary entries and _Templates, DictionaryLaw, Tools/dictionary/dictionary.py. Use before moving or adding a balance number or a dictionary entry.",
  "numeric files (Data/Balance), moving numbers, BalanceCheck and the probe, the dictionary and its law",
  {"SKILL.md": None}),
 "fableland-hud-ui": ("The HUD and menus",
  "Fableland caveats on the HUD and menus: Hud.tscn (HpBlockBar, skill slots and labels, portraits), the title page, the Testing screen, the save book, shelter panels, the dictionary viewer, Control layout, UI shortcuts, the debug overlay, BBCode. Use before changing a HUD element, a menu or a page, or when UI overlaps, swallows clicks or takes keys.",
  "the HUD, menus and pages, Control layout, UI shortcuts, the debug overlay",
  {"references/caveats.md": "All of this topic's caveats."}),
 "fableland-headless-checks": ("Writing headless checks",
  "Fableland caveats on writing headless checks and probes: the x8 speed-up, physics ticks versus process frames, waiting for a state instead of ticks, VirtualPad taps, premises, mutation runs, flaky timing, what a check proves. Use before writing or changing a check scene or probe (BossFightCheck, RunWalkCheck, FeedbackCheck and the rest), or when a check is flaky, passes for the wrong reason or a mutant survives.",
  "writing checks and probes: ticks, frames and the speed-up, pads, premises, mutation runs",
  {"references/timing.md": "Time in a check: physics ticks and process frames under the x8 speed-up, VirtualPad taps and holds, real-time limits, flaky waits, measuring physics.",
   "references/premises-and-proof.md": "What a check proves: premises read from the state, mutation runs, lookups that must also say none, restored sources, probes that start in the wrong place."}),
 "fableland-dev-tooling": ("Dev tooling",
  "Fableland caveats on dev tooling: launching Godot (arm64, never from Anaconda's python), --import and the import cache, .cs.uid files, worktrees, branches and version numbers, merges and conflict markers, hand-offs, captures and windowed runs (open --stdout, --fixed-fps, a scratch HOME), macOS shell quirks. Use before running Godot from a script, capturing, merging or bumping a version, or when a run hangs, a build is stale or a merge goes wrong.",
  "launching Godot, imports, worktrees and versions, merges, hand-offs, captures, shell quirks",
  {"references/caveats.md": "All of this topic's caveats."}),
 "fableland-godot-csharp": ("Godot and C# facts",
  "Fableland caveats on Godot 4.7 and C# facts: node names, _Ready and AddChild order, freed nodes, C# events and signals, Area2D monitoring, _Draw order, hand-written .tscn (uid, load_steps), System.Text.Json, compiler errors (CS0108, CS0162, CS0266, CS0826), shadowing inherited members, autoloads. Use when writing engine-facing C# or a .tscn, or on a build error or engine behaviour that surprises you.",
  "Godot 4.7 engine facts, .tscn files, C# and compiler errors, System.Text.Json",
  {"references/nodes-and-scenes.md": "The engine: node names, _Ready and AddChild order, freed nodes, Area2D monitoring, drawing, .tscn files, import settings, autoloads, Godot 4.7 facts.",
   "references/csharp-and-build.md": "C# and the build: compiler errors, shadowing inherited names, System.Text.Json, JSON numbers, LINQ, out arguments, hot paths."}),
}

INTRO = """# {title}: Fableland caveats

Bugs this project has already hit here, and the rules they taught (symptom, rule, why), moved word
for word from `KNOWLEDGE.md` in {version}, newest first. {read}

- Fableland's own rules (`CLAUDE.md`, the always-read core in `KNOWLEDGE.md`, `Docs/Tech/`) win over
  the general gamedev skills where they differ.
- A citation such as "KNOWLEDGE v0.12.25" elsewhere in the repo names a caveat by its version tag:
  `grep -rn 'v0.12.25' .claude/skills/`.
- After a bug fix in this area, add its caveat here: a `###` section tagged with the version, at the
  top of the matching file (newest first).
- A section whose caveats span topics was split; the line under its title names the skills that
  hold the rest.
"""

# The three lines of the Conventions that pointed "below" at caveats (1-based, in the old file).
POINTERS = {
 107: ('caveat below for why this needed its own bookkeeping beyond "refresh on floor".',
       'v0.2.0 coyote caveat (`fableland-units-physics`) for why this needed its own bookkeeping beyond "refresh on floor".'),
 194: ("API-existence or type errors — say so, and log anything a later compile surfaces below.",
       "API-existence or type errors — say so, and log anything a later compile surfaces as a caveat in its topic skill."),
 197: ("It is also an x86_64 binary: **never launch Godot from it** (caveat below, v0.11.2).",
       "It is also an x86_64 binary: **never launch Godot from it** (caveat v0.11.2, `fableland-dev-tooling`)."),
}

CORE_HEAD = """# KNOWLEDGE.md — Fableland engineering knowledge

Durable, cross-session knowledge for working on this Godot 4.7 (.NET/C#) project.
**Read this before writing code**: the Conventions below, every session. The caveats (bugs we have
hit and the rules they taught) live in topic skills under `.claude/skills/fableland-*/`, listed at
the end; load the ones your task touches. When you fix a bug, add a caveat to the matching topic
skill so the next session doesn't repeat the mistake (see the workflow rule in `CLAUDE.md`).

For architecture, controls, and the file map, see `Migration.md` §0.

---
"""

CORE_TAIL = """## Caveat topics ({version})

Until v0.18.1 the caveats followed the Conventions in this file. They now live, word for word, in
seventeen project skills: Claude Code loads one when a task matches its description, and any other
agent reads `.claude/skills/fableland-*/` as plain Markdown. Each skill's `SKILL.md` names its files.

| Skill | Its caveats cover |
|---|---|
{rows}

**Adding a caveat** (after any bug fix): symptom, rule, why, as a `###` section tagged with the
version, at the top (newest first) of the matching file of the matching skill; its `SKILL.md` says
which file holds what. If no topic fits, start `.claude/skills/fableland-<topic>/SKILL.md` (front
matter: a `name` equal to the folder and a `description` that opens with the topic's classes, files
and symptoms) and add a row to this table.

**Finding a cited caveat:** a citation such as "KNOWLEDGE v0.12.25" or "(caveat v0.12.23)" names a
caveat by its version tag: `grep -rn 'v0.12.25' .claude/skills/`.

`Tools/knowledge/check_split.py` proves the split: every caveat of the old file is in exactly one
topic file, word for word, under its section's title.
"""


def repo_root():
    return subprocess.check_output(["git", "rev-parse", "--show-toplevel"], text=True).strip()


def read_source(path):
    if path:
        return open(path, encoding="utf-8").read()
    return subprocess.check_output(["git", "show", f"{SOURCE_REV}:KNOWLEDGE.md"], text=True)


def read_map(path):
    rows = []
    for row in open(path, encoding="utf-8"):
        row = row.rstrip("\n")
        if not row or row.startswith("#"):
            continue
        line, bullets, skill, file = row.split("\t")
        rows.append((int(line), bullets, skill, file))
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", help="the old KNOWLEDGE.md (default: git show %s:KNOWLEDGE.md)" % SOURCE_REV)
    ap.add_argument("--force", action="store_true", help="overwrite existing fableland-* skills")
    a = ap.parse_args()
    root = repo_root()
    skills_dir = os.path.join(root, ".claude", "skills")
    existing = [d for d in os.listdir(skills_dir) if d.startswith("fableland-")] if os.path.isdir(skills_dir) else []
    if existing and not a.force:
        sys.exit("fableland-* skills exist already; the split ran. Use --force only if no caveat was added since.")

    lines = read_source(a.source).split("\n")
    s, e = caveat_region(lines)
    secs = {sec["line"]: sec for sec in sections(lines, s, e)}
    rows = read_map(os.path.join(os.path.dirname(os.path.abspath(__file__)), "topic_map.tsv"))
    parts_of = {}
    for line, bullets, skill, file in rows:
        parts_of.setdefault(line, []).append((bullets, skill, file))
    assert set(parts_of) == set(secs), "topic_map.tsv and the source disagree on the sections"

    out = {}  # (skill, file) -> [part text]
    for line in sorted(secs):
        sec = secs[line]
        body = sec["body"]
        pre, bl = split_body(body)
        parts = parts_of[line]
        for bullets, skill, file in parts:
            assert skill in SKILLS and file in SKILLS[skill][3], (line, skill, file)
            if bullets == "all":
                assert len(parts) == 1, line
                raw = [sec["header"]] + body
                while raw and raw[-1].strip() == "":
                    raw.pop()
                text = raw
            else:
                idx = [int(x) for x in bullets.split(",")]
                others = sorted({sk for _, sk, _ in parts if sk != skill})
                text = [sec["header"]]
                if body and body[0].strip() == "":
                    text.append("")
                text += [NOTE.format(", ".join(f"`{o}`" for o in others)), ""]
                assert not pre, f"section {line} has a preamble and is split"
                for i in idx:
                    text += bl[i - 1]
            out.setdefault((skill, file), []).append("\n".join(text))
        covered = sorted(int(x) for b, _, _ in parts for x in (range(1, len(bl) + 1) if b == "all" else b.split(",")))
        assert covered == list(range(1, len(bl) + 1)), f"section {line}: bullets {covered} of {len(bl)}"

    for skill, (title, desc, _, files) in SKILLS.items():
        d = os.path.join(skills_dir, skill)
        os.makedirs(d, exist_ok=True)
        inline = "SKILL.md" in files
        if inline:
            read = "Read them before you change this area."
        else:
            read = "Read the file below that matches your task before you change this area."
        head = f"---\nname: {skill}\ndescription: {json.dumps(desc, ensure_ascii=False)}\n---\n\n" + INTRO.format(title=title, version=VERSION, read=read)
        if inline:
            body = "\n## Caveats\n\n" + "\n\n".join(out[(skill, "SKILL.md")]) + "\n"
        else:
            body = "\n## Files\n\n" + "\n".join(f"- `{f}`: {what}" for f, what in files.items()) + "\n"
            os.makedirs(os.path.join(d, "references"), exist_ok=True)
            for f, what in files.items():
                sub = "Fableland caveats" if what.startswith("All of") else what.split(":")[0].rstrip(".")
                ref = (f"# {title}: {sub}\n\n"
                       f"Part of the `{skill}` skill: caveats moved word for word from `KNOWLEDGE.md` in {VERSION}, "
                       f"newest first. A new caveat goes at the top, under this line.\n\n"
                       + "\n\n".join(out[(skill, f)]) + "\n")
                open(os.path.join(d, f), "w", encoding="utf-8").write(ref)
        open(os.path.join(d, "SKILL.md"), "w", encoding="utf-8").write(head + body)
    unused = set(out) - {(sk, f) for sk, v in SKILLS.items() for f in v[3]}
    assert not unused, unused

    conv = lines[10:200]  # old lines 11..200: "## Conventions" .. the "---" after it and a blank
    assert conv[0] == "## Conventions" and conv[-2] == "---", (conv[0], conv[-2])
    for n, (old, new) in POINTERS.items():
        assert conv[n - 11] == old, (n, conv[n - 11])
        conv[n - 11] = new
    rows_md = "\n".join(f"| `{sk}` | {v[2]} |" for sk, v in SKILLS.items())
    core = CORE_HEAD + "\n" + "\n".join(conv) + "\n" + CORE_TAIL.format(version=VERSION, rows=rows_md)
    open(os.path.join(root, "KNOWLEDGE.md"), "w", encoding="utf-8").write(core)
    print(f"wrote {len(SKILLS)} skills and the core")


if __name__ == "__main__":
    main()
