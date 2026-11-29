#!/usr/bin/env python3
"""Bring data written at 32 px per metre on the 2 m grid to 64 px per metre on the 1 m grid.

    /opt/homebrew/bin/python3 Tools/scale64/scale64.py status
    /opt/homebrew/bin/python3 Tools/scale64/scale64.py incoming <base-commit> <branch>
    /opt/homebrew/bin/python3 Tools/scale64/scale64.py maps|sidecars|scenes [files...]
    /opt/homebrew/bin/python3 Tools/scale64/scale64.py fixture

Each kind of file says by itself whether it has been converted, so every command can be
run again safely:

    a map       "Version": 3                      (2 = the 2 m grid)
    a sidecar   "cellMeters": 1                   (absent = the 2 m grid)
    a scene     metadata/pixels_per_meter = 64    on its root node (absent = 32 px/m)

Without file arguments `maps`, `sidecars` and `scenes` take every file of their kind in the
repository — right for a tree that is wholly from before the change. On a tree that already
has the change, a scene made after it has no mark either, so name the files, or use
`incoming`, which converts exactly what a branch cut before the change added or touched.
`status` only reports. README.md beside this file has the whole recipe for landing such a
branch, C# included.
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(REPO / "Tools"))
import grid  # noqa: E402


def rel(path: Path) -> str:
    try:
        return str(Path(path).resolve().relative_to(REPO))
    except ValueError:
        return str(path)


def all_maps():
    return sorted((REPO / "Maps").rglob("*.json"))


def all_sidecars():
    return sorted((REPO / "Assets").rglob("*.tile.json"))


def all_scenes():
    return sorted((REPO / "Scenes").rglob("*.tscn")) + sorted(REPO.glob("*.tscn"))


def is_map(path: Path) -> bool:
    return path.suffix == ".json" and not path.name.endswith(".tile.json") and "Maps" in Path(rel(path)).parts[:1]


# ------------------------------------------------------------------ commands


def do_sidecars(paths, write=True):
    changed = []
    for path in paths:
        data = json.loads(path.read_text(encoding="utf-8"))
        if grid.upgrade_sidecar(data):
            changed.append(path)
            if write:
                path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return changed


def do_maps(paths, write=True):
    import render_map_preview as preview
    tiles = preview.load_tiles()
    changed = []
    for path in paths:
        doc = json.loads(path.read_text(encoding="utf-8"))
        if "Layers" not in doc or "Id" not in doc:
            continue
        if grid.upgrade_map(doc, tiles):
            changed.append(path)
            if write:
                path.write_text(grid.map_text(doc), encoding="utf-8")
    return changed


def do_scenes(paths, write=True):
    changed, notes = [], []
    for path in paths:
        text = path.read_text(encoding="utf-8")
        new, said = grid.upgrade_scene_text(text, rel(path))
        notes += said
        if new != text:
            changed.append(path)
            if write:
                path.write_text(new, encoding="utf-8")
    return changed, notes


def report(kind, changed, verb="converted"):
    print(f"{kind}: {len(changed)} {verb}")
    for path in changed:
        print("   ", rel(path))


def cmd_status(_args):
    left = 0
    stale_maps = do_maps(all_maps(), write=False)
    stale_side = do_sidecars(all_sidecars(), write=False)
    stale_scenes, _ = do_scenes(all_scenes(), write=False)
    report("maps still on the 2 m grid", stale_maps, "found")
    report("sidecars still on the 2 m grid", stale_side, "found")
    report("scenes without the 64 px/m mark", stale_scenes, "found")
    left = len(stale_maps) + len(stale_side) + len(stale_scenes)
    if stale_scenes:
        print("    (a scene made after the change has no mark and needs none — convert only scenes from before it)")
    return 1 if left else 0


def cmd_kind(args):
    paths = [Path(p).resolve() for p in args.files]
    if args.cmd == "sidecars":
        report("sidecars", do_sidecars(paths or all_sidecars()))
    elif args.cmd == "maps":
        report("maps", do_maps(paths or all_maps()))
    else:
        changed, notes = do_scenes(paths or all_scenes())
        report("scenes", changed)
        for note in notes:
            if "left alone" not in note:
                print("  note:", note)
    return 0


def cmd_incoming(args):
    """Convert what a branch from before the change added or touched: the files that differ
    between <base> and <tip>, as they are in the working tree now."""
    names = subprocess.run(["git", "-C", str(REPO), "diff", "--name-only", "--diff-filter=AMR", args.base, args.tip],
                           check=True, capture_output=True, text=True).stdout.split("\n")
    paths = [REPO / n for n in names if n and (REPO / n).exists()]
    sidecars = [p for p in paths if p.name.endswith(".tile.json")]
    maps = [p for p in paths if is_map(p)]
    scenes = [p for p in paths if p.suffix == ".tscn"]
    code = [p for p in paths if p.suffix in (".cs", ".py")]
    report("sidecars", do_sidecars(sidecars))
    report("maps", do_maps(maps))
    changed, notes = do_scenes(scenes)
    report("scenes", changed)
    for note in notes:
        if "left alone" not in note or "already" in note:
            print("  note:", note)
    if code:
        print(f"code the branch touched ({len(code)} files) — NOT converted, read README.md §3:")
        for p in code:
            print("   ", rel(p))
    return 0


FIXTURE_2M = {
    "Version": 2, "Id": "scale64_fixture", "Name": "Scale 64 fixture", "World": "KH", "Worlds": ["KH"],
    "HardshipLevels": [2], "Goals": ["claim"], "Terrain": "*",
    "FoeCompositions": [{"Level": 0, "CrabWeight": 50, "SeagullWeight": 50}],
    "FoeSpawnRules": {"CrabMaxCellY": 6, "SeagullMinCellY": 3},
    "CreatedUtc": "2026-11-28T00:00:00.0000000Z", "ModifiedUtc": "2026-11-28T00:00:00.0000000Z",
    "Canvas": {"Type": "solidColor", "Color": "#111B3D", "ModeId": None},
    "Layers": [
        {"Role": "farview", "Name": "Drift", "ParallaxX": 0.2, "ParallaxY": 0.3, "Loop": True, "Collision": False,
         "Tint": "#8090A0", "Opacity": 0.8, "SwayAmplitudePx": 1.5, "SwayPeriodSec": 4.0,
         "AutoScrollX": -6.0, "AutoScrollY": 0.5, "GridW": 16, "GridH": 12,
         "Tiles": [{"DefId": "deco.flower", "X": 3, "Y": 2, "FlipX": True},
                   {"DefId": "rule.cloudZone", "X": 5, "Y": 1}, {"DefId": "rule.cloudZone", "X": 6, "Y": 1}]},
        {"Role": "battlefield", "Name": "Battlefield", "ParallaxX": 1.0, "ParallaxY": 1.0, "Loop": False, "Collision": True,
         "Tint": None, "Opacity": 1.0, "SwayAmplitudePx": 0.0, "SwayPeriodSec": 4.0,
         "AutoScrollX": 0.0, "AutoScrollY": 0.0, "GridW": 20, "GridH": 12,
         "Tiles": [
             {"DefId": "ground.stone", "X": 0, "Y": 11}, {"DefId": "ground.stone", "X": 1, "Y": 11},
             {"DefId": "ground.kh_earth", "X": 2, "Y": 11}, {"DefId": "ground.kh_earth", "X": 3, "Y": 10, "SubX": 2},
             {"DefId": "ground.kh_slope", "X": 4, "Y": 9}, {"DefId": "ground.kh_slope", "X": 8, "Y": 9, "FlipX": True},
             {"DefId": "hazard.hc_lava", "X": 12, "Y": 11}, {"DefId": "hazard.hc_lava", "X": 13, "Y": 11},
             {"DefId": "platform.bench", "X": 6, "Y": 5, "SubX": 1, "SubY": -1},
             {"DefId": "platform.bench", "X": 9, "Y": 5, "SubX": 3, "SubY": 2},
             {"DefId": "platform.bench", "X": 12, "Y": 5, "SubX": -3, "SubY": -2, "FlipX": True},
             {"DefId": "platform.bench", "X": 0, "Y": 0, "SubX": -2, "SubY": -1},
             {"DefId": "platform.bench", "X": 18, "Y": 3, "SubX": 2},
             {"DefId": "hazard.bonfire", "X": 15, "Y": 10, "SubY": 3},
             {"DefId": "softvolume.palm_tree", "X": 16, "Y": 5},
             {"DefId": "spawn.character", "X": 1, "Y": 10, "SubX": 2},
             {"DefId": "spawn.respawn", "X": 2, "Y": 8}, {"DefId": "spawn.enemy", "X": 17, "Y": 2, "SubX": -1, "SubY": 3,
                                                           "Props": {"foeTable": "crabPatrol"}},
             {"DefId": "goal.level", "X": 10, "Y": 3},
         ]},
        {"Role": "closeview", "Name": "Foreground", "ParallaxX": 1.0, "ParallaxY": 1.0, "Loop": False, "Collision": False,
         "Tint": None, "Opacity": 1.0, "SwayAmplitudePx": 0.0, "SwayPeriodSec": 4.0,
         "AutoScrollX": 0.0, "AutoScrollY": 0.0, "GridW": 20, "GridH": 12,
         "Tiles": [{"DefId": "deco.column", "X": 19, "Y": 8, "SubX": 3}]},
    ],
}


def cmd_fixture(_args):
    """Write the pair that holds this module and MapGridUpgrade.cs to one answer."""
    import render_map_preview as preview
    out = HERE / "fixtures"
    out.mkdir(exist_ok=True)
    old = json.loads(json.dumps(FIXTURE_2M))
    (out / "grid2m.json").write_text(grid.map_text(old), encoding="utf-8")
    new = json.loads(json.dumps(FIXTURE_2M))
    grid.upgrade_map(new, preview.load_tiles())
    (out / "grid1m.json").write_text(grid.map_text(new), encoding="utf-8")
    print("wrote", rel(out / "grid2m.json"), "and", rel(out / "grid1m.json"))
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("status", help="list what is still at 32 px/m / on the 2 m grid; exit 1 if anything is")
    for kind in ("maps", "sidecars", "scenes"):
        k = sub.add_parser(kind, help=f"convert {kind} (all of them, or the files named)")
        k.add_argument("files", nargs="*")
    inc = sub.add_parser("incoming", help="convert the data files a branch from before the change added or touched")
    inc.add_argument("base", help="the commit the branch was cut from (127f3b0 for the five sessions of 2026-11-28)")
    inc.add_argument("tip", help="the branch's tip")
    sub.add_parser("fixture", help="rewrite fixtures/grid2m.json and grid1m.json")
    args = ap.parse_args()
    handler = {"status": cmd_status, "incoming": cmd_incoming, "fixture": cmd_fixture}.get(args.cmd, cmd_kind)
    sys.exit(handler(args))


if __name__ == "__main__":
    main()
