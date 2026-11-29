#!/usr/bin/env python3
"""Rewrite typed pixel numbers in C# as metres, from a list of where they are.

    /opt/homebrew/bin/python3 Tools/scale64/px_literals.py spec.txt [--dry]

A world-space number typed in pixels (`MoveSpeed = 320f`) was a number of 32-px metres. This
tool rewrites the ones a person has pointed at, so that the value in metres is exactly what
it was and the pixels follow `Units.PixelsPerMeter`:

    320f   ->  Units.Px(10f)                  a size, a speed, a range: metres
    3f @v  ->  Units.ViewPx(3f)               a size for the eye (a stroke, a wobble): design pixels
    in a `const` declaration the same, as a constant expression:
    320f   ->  10f * Units.PixelsPerMeter     ;   3f @v -> 3f * Units.WorldPerViewPixel

Spec lines (others are ignored, so a spec can carry notes):

    Scripts/Foes/BaseFoe.cs:35: 90f
    Scripts/Foes/CrabFoe.cs:94: 24f*            every occurrence on the line (-24f, 24f)
    Scripts/Hazard/Hazard.cs:145: 3f@v
    Scripts/X.cs:12: 40f 24f 2f@v               several tokens on one line

A token is matched as a whole number (`2f` does not match inside `24f` or `0.2f`), and each
edit is checked: a token that is not on its line stops the run before anything is written.
The line numbers are those of the file as it is when the spec is written; all edits to a
file are applied in one pass, so they stay valid.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
OLD_PPM = 32.0


def metres(value: float) -> str:
    m = value / OLD_PPM
    text = repr(m)
    if text.endswith(".0"):
        text = text[:-2]
    return text + "f"


def rewrite(token: str, view: bool, const: bool) -> str:
    number = float(token.rstrip("f"))
    if view:
        return f"{token} * Units.WorldPerViewPixel" if const else f"Units.ViewPx({token})"
    return f"{metres(number)} * Units.PixelsPerMeter" if const else f"Units.Px({metres(number)})"


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    dry = "--dry" in sys.argv
    spec = Path(args[0]).read_text(encoding="utf-8").split("\n")
    edits = {}
    for raw in spec:
        m = re.match(r"\s*(\S+\.cs):(\d+):\s*(.+?)\s*$", raw)
        if not m:
            continue
        path = m.group(1) if m.group(1).startswith("Scripts/") else "Scripts/" + m.group(1)
        edits.setdefault(path, []).append((int(m.group(2)), m.group(3).split()))

    errors, total = [], 0
    for path, items in sorted(edits.items()):
        file = REPO / path
        lines = file.read_text(encoding="utf-8").split("\n")
        for line_no, tokens in items:
            if line_no > len(lines):
                errors.append(f"{path}:{line_no}: no such line")
                continue
            line = lines[line_no - 1]
            const = bool(re.search(r"\bconst\b", line))
            for spec_token in tokens:
                every = spec_token.endswith("*") or "*@" in spec_token
                view = spec_token.replace("*", "").endswith("@v")
                token = spec_token.replace("*", "").replace("@v", "")
                pattern = re.compile(r"(?<![\w.])" + re.escape(token) + r"(?![\w.])")
                found = len(pattern.findall(line))
                if found == 0 or (found > 1 and not every):
                    errors.append(f"{path}:{line_no}: '{token}' occurs {found} time(s): {line.strip()[:90]}")
                    continue
                line = pattern.sub(lambda _m: rewrite(token, view, const), line)
                total += found
            lines[line_no - 1] = line
        if not dry and not errors:
            file.write_text("\n".join(lines), encoding="utf-8")
    for e in errors:
        print("ERROR", e)
    print(f"{'would rewrite' if dry or errors else 'rewrote'} {total} number(s) in {len(edits)} file(s)" + (" — nothing written" if errors else ""))
    sys.exit(1 if errors else 0)


if __name__ == "__main__":
    main()
