#!/usr/bin/env python3
"""Where the full-size generated images live.

A generated image is 1-8 MB; the whole set is half a gigabyte, so git carries previews only
(`Docs/Art/Realms/<Realm>/…`, `Docs/Art/StyleExploration/…`). The full-size files are what
every kit is rebuilt from (`Tools/realm_art/beach.py`, `Tools/foe_art/build_foes.py`,
`Tools/overworld_art/build_kits.py`), so they need a home that outlives a worktree.

Search order, first hit wins (`find`), and where a new file is written (`home`):

1. `$FABLELAND_ART_ORIGINALS` — any folder the owner chooses.
2. `<main checkout>/ArtOriginals/` — beside `.secrets/`, found from every worktree through
   git's common directory (the trick of KNOWLEDGE v0.12.22). Git-ignored; a `.gdignore`
   inside keeps Godot from importing it. Files may sit in per-realm subfolders.
3. `Docs/Art/StyleExploration/_originals/` of this checkout — where they were first saved.
4. The same folder in any sibling worktree — read only, with a note on stderr: that is where
   the first 215 files still are until the owner says where to copy them.

    python3 Tools/art_originals.py            # print the folders and how many files each has
    python3 Tools/art_originals.py VK-B       # print where one image is
"""
from __future__ import annotations

import os
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
LEGACY_REL = Path("Docs") / "Art" / "StyleExploration" / "_originals"
LEGACY = REPO / LEGACY_REL
HOME_NAME = "ArtOriginals"


def main_checkout() -> Path | None:
    """The checkout that owns `.git/` — a worktree's files die with it, this one's do not."""
    try:
        out = subprocess.run(["git", "-C", str(REPO), "rev-parse", "--path-format=absolute", "--git-common-dir"],
                             capture_output=True, text=True, check=True).stdout.strip()
        return Path(out).parent if out else None
    except Exception:
        return None


def durable() -> Path | None:
    """The folder that survives a worktree, if one is set up."""
    env = os.environ.get("FABLELAND_ART_ORIGINALS")
    if env:
        return Path(env).expanduser()
    main = main_checkout()
    if main and (main / HOME_NAME).is_dir():
        return main / HOME_NAME
    return None


def home() -> Path:
    """Where a newly fetched original is written."""
    return durable() or LEGACY


def roots() -> list[Path]:
    """Every folder searched, in order; the last ones are other worktrees' legacy folders."""
    found: list[Path] = []
    d = durable()
    if d:
        found.append(d)
    found.append(LEGACY)
    main = main_checkout()
    if main:
        for other in sorted((main / ".claude" / "worktrees").glob("*/" + str(LEGACY_REL))):
            if other.resolve() != LEGACY.resolve():
                found.append(other)
        if (main / LEGACY_REL).resolve() != LEGACY.resolve():
            found.append(main / LEGACY_REL)
    return [p for p in found if p.is_dir()]


def find(image_id: str, quiet: bool = False) -> Path | None:
    """The full-size file of an image id (`VK-B`, `VKB-VK-SKY`), or None."""
    name = image_id if image_id.lower().endswith(".png") else image_id + ".png"
    for i, root in enumerate(roots()):
        hit = root / name
        if not hit.exists():
            deeper = sorted(root.glob("*/" + name))
            hit = deeper[0] if deeper else hit
        if hit.exists():
            if not quiet and root != durable() and root != LEGACY:
                print("note: %s is read from another worktree (%s)" % (name, root), file=sys.stderr)
            return hit
    return None


class _Search(type(Path())):
    """`home()` as a folder whose `/` looks in every root: `folder / "VK-B.png"` is that file
    wherever it is, and a path under `home()` when it is nowhere (so the caller's own
    "missing original" message still names a sensible place)."""

    def __truediv__(self, name):
        hit = find(str(name), quiet=True) if str(name).lower().endswith(".png") else None
        return hit if hit is not None else Path(str(self)) / name


def search_folder() -> Path:
    """The default `--src` of every kit tool: they all read `src / f"{id}.png"`."""
    return _Search(str(home()))


if __name__ == "__main__":
    if len(sys.argv) > 1:
        for arg in sys.argv[1:]:
            print(arg, "->", find(arg, quiet=True))
    else:
        print("new files are written to:", home(), "(durable)" if durable() else "(this checkout only — not durable)")
        for r in roots():
            n = sum(1 for _ in r.rglob("*.png"))
            mb = sum(f.stat().st_size for f in r.rglob("*.png")) / 1e6
            print("  %4d files %7.1f MB  %s" % (n, mb, r))
