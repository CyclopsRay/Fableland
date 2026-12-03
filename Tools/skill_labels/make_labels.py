#!/usr/bin/env python3
"""The protagonists' skill labels (the owner, 2026-12-04): one picture per skill 1 and skill 2.

    python3 Tools/skill_labels/make_labels.py            # writes every label
    python3 Tools/skill_labels/make_labels.py --check    # only checks the written files

The owner's rule: "It must only be black and grey, or transparent ... in the future we want to
generate their skill label differently to all realms, so in each world the art will be different.
To simplify the generation process and make those label still easy to recognize, we must only use
black, different grey and transparent background." So every label is drawn with the five inks
below and nothing else: a realm's version maps each ink to a colour of its own (or is painted
from this one), and the shapes stay the same, so a player who knows the label knows it in any world.

Each label is a 128 x 128 SVG, a bold pictogram on a transparent ground, read at the HUD's 44 px:
a black outline (6-7 px here, ~2 px there) around light and mid fills. Written to
`Assets/Sprites/Protagonists/<Id>/UI/Labels/skill1.svg` and `skill2.svg`; the dictionary's
ability entries name them in `labels` (Data/Dictionary/Protagonists, Docs/Dictionary.gdd §3) and
the HUD shows the fighter's own (`Scripts/UI/SkillLabels.cs`). Godot draws SVG paths and shapes,
never text: a label has no letters.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "Assets" / "Sprites" / "Protagonists"

# The five inks: black and four greys (R = G = B), plus transparency.
K = "#0D0D0D"   # ink: outlines, pupils, bands
D = "#3C3C3C"   # dark grey
M = "#7A7A7A"   # mid grey
L = "#B9B9B9"   # light grey
W = "#EDEDED"   # near white: the brightest fill
INKS = {K, D, M, L, W}
LINE = f'stroke="{K}" stroke-width="6" stroke-linejoin="round" stroke-linecap="round"'


def svg(body: str) -> str:
    return ('<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">\n'
            + body.strip() + "\n</svg>\n")


def star(cx, cy, r_out, r_in, rot=-90):
    import math
    pts = []
    for i in range(10):
        r = r_out if i % 2 == 0 else r_in
        a = math.radians(rot + i * 36)
        pts.append(f"{cx + r * math.cos(a):.1f},{cy + r * math.sin(a):.1f}")
    return " ".join(pts)


LABELS = {
    # Pomegraknight — Blush: she sets herself alight (a flame with its hot heart).
    ("Pomegraknight", "skill1"): f'''
<path d="M64 118 C40 118 26 101 28 81 C30 65 40 57 42 41 C49 49 52 55 54 61 C54 44 58 26 66 8
         C72 26 82 34 80 50 C86 44 90 36 90 26 C100 40 104 60 102 80 C100 102 86 118 64 118 Z"
      fill="{M}" {LINE}/>
<path d="M64 107 C52 107 44 97 46 85 C48 75 56 71 58 59 C64 67 68 73 68 81 C72 77 74 71 76 67
         C84 77 84 89 82 95 C78 103 72 107 64 107 Z" fill="{W}"/>
<path d="M64 101 C58 101 54 96 55 90 C56 85 60 83 62 78 C66 83 70 87 69 93 C68 98 66 101 64 101 Z" fill="{L}"/>
<circle cx="24" cy="32" r="5" fill="{L}" {LINE.replace('6"', '4"')}/>
<circle cx="106" cy="16" r="4" fill="{L}" {LINE.replace('6"', '4"')}/>
''',
    # Pomegraknight — Pome Seed Eruption: seeds burst up from a split pomegranate.
    ("Pomegraknight", "skill2"): f'''
<path d="M30 118 C30 100 44 90 64 90 C84 90 98 100 98 118 Z" fill="{M}" {LINE}/>
<path d="M50 92 L56 100 L64 92 L72 100 L78 92" fill="none" {LINE.replace('6"', '4"')}/>
<g fill="{D}" {LINE.replace('6"', '5"')}>
  <ellipse cx="22" cy="62" rx="9" ry="13" transform="rotate(-50 22 62)"/>
  <ellipse cx="42" cy="34" rx="9" ry="13" transform="rotate(-25 42 34)"/>
  <ellipse cx="64" cy="22" rx="9" ry="13"/>
  <ellipse cx="86" cy="34" rx="9" ry="13" transform="rotate(25 86 34)"/>
  <ellipse cx="106" cy="62" rx="9" ry="13" transform="rotate(50 106 62)"/>
</g>
<g fill="{W}">
  <circle cx="19" cy="57" r="3"/><circle cx="39" cy="28" r="3"/><circle cx="61" cy="16" r="3"/>
  <circle cx="83" cy="28" r="3"/><circle cx="103" cy="57" r="3"/>
</g>
<g fill="none" stroke="{M}" stroke-width="4" stroke-linecap="round">
  <path d="M48 80 L38 68"/><path d="M64 80 L64 62"/><path d="M80 80 L90 68"/>
</g>
''',
    # PumpKing — Soul Form: his soul leaves the body (a ghost with the pumpkin's stem).
    ("PumpKing", "skill1"): f'''
<path d="M60 18 C58 10 62 6 68 4" fill="none" stroke="{K}" stroke-width="7" stroke-linecap="round"/>
<path d="M30 114 L30 60 C30 32 46 16 64 16 C82 16 98 32 98 60 L98 114 L87 103 L76 114 L64 103
         L52 114 L41 103 Z" fill="{W}" {LINE}/>
<ellipse cx="51" cy="58" rx="7" ry="10" fill="{K}"/>
<ellipse cx="77" cy="58" rx="7" ry="10" fill="{K}"/>
<ellipse cx="64" cy="82" rx="7" ry="9" fill="{D}"/>
<path d="M38 40 C42 30 50 26 56 25" fill="none" stroke="{L}" stroke-width="5" stroke-linecap="round"/>
<g fill="none" stroke="{M}" stroke-width="4" stroke-linecap="round">
  <path d="M14 90 C10 80 14 72 10 62"/><path d="M114 90 C118 80 114 72 118 62"/>
</g>
''',
    # PumpKing — Pump Up: the head swells (a pumpkin pushing outward).
    ("PumpKing", "skill2"): f'''
<rect x="57" y="22" width="14" height="20" rx="3" fill="{D}" {LINE} transform="rotate(10 64 32)"/>
<ellipse cx="44" cy="76" rx="21" ry="30" fill="{M}" {LINE}/>
<ellipse cx="84" cy="76" rx="21" ry="30" fill="{M}" {LINE}/>
<ellipse cx="64" cy="75" rx="20" ry="33" fill="{L}" {LINE}/>
<path d="M58 58 C56 66 56 80 58 92" fill="none" stroke="{W}" stroke-width="5" stroke-linecap="round"/>
<g fill="none" stroke="{K}" stroke-width="7" stroke-linecap="round" stroke-linejoin="round">
  <path d="M16 62 L6 76 L16 90"/><path d="M112 62 L122 76 L112 90"/>
</g>
''',
    # Cleopastar — Nut's Decree: she names a point and the stars glide to it.
    ("Cleopastar", "skill1"): f'''
<circle cx="108" cy="24" r="12" fill="none" stroke="{K}" stroke-width="5"/>
<path d="M108 6 L108 16 M108 32 L108 42 M90 24 L100 24 M116 24 L126 24" stroke="{K}" stroke-width="4" stroke-linecap="round"/>
<g stroke="{K}" stroke-width="6" stroke-linecap="round">
  <path d="M8 56 L30 56"/><path d="M4 72 L32 72"/><path d="M12 88 L34 88"/>
</g>
<polygon points="{star(70, 72, 32, 14)}" fill="{W}" {LINE}/>
<polygon points="{star(70, 72, 14, 6)}" fill="{L}"/>
''',
    # Cleopastar — Eye of Ra: the eye of the sun.
    ("Cleopastar", "skill2"): f'''
<circle cx="64" cy="58" r="44" fill="{L}"/>
<path d="M22 40 C44 26 84 26 108 38" fill="none" stroke="{K}" stroke-width="7" stroke-linecap="round"/>
<path d="M16 62 C36 38 92 38 112 62 C92 84 36 84 16 62 Z" fill="{W}" {LINE}/>
<circle cx="64" cy="61" r="15" fill="{K}"/>
<circle cx="59" cy="56" r="4" fill="{W}"/>
<path d="M52 80 L48 112" fill="none" stroke="{K}" stroke-width="7" stroke-linecap="round"/>
<path d="M80 79 C84 98 104 102 108 90 C111 81 100 77 96 86" fill="none" stroke="{K}" stroke-width="6" stroke-linecap="round"/>
''',
    # Pixolotl — RANIBOBER: she winds the tape back (rewind inside a turning-back arrow).
    ("Pixolotl", "skill1"): f'''
<path d="M92 30 A44 44 0 1 0 108 64" fill="none" stroke="{K}" stroke-width="16" stroke-linecap="round"/>
<path d="M92 30 A44 44 0 1 0 108 64" fill="none" stroke="{M}" stroke-width="7" stroke-linecap="round"/>
<polygon points="108,36 95,62 121,62" fill="{M}" {LINE}/>
<polygon points="62,46 62,82 36,64" fill="{W}" {LINE}/>
<polygon points="86,46 86,82 60,64" fill="{W}" {LINE}/>
''',
    # Pixolotl — SOBRECARGA: her own time runs fast (a stopwatch struck by lightning).
    ("Pixolotl", "skill2"): f'''
<rect x="54" y="8" width="20" height="14" rx="3" fill="{D}" {LINE}/>
<rect x="96" y="20" width="14" height="10" rx="3" fill="{D}" {LINE} transform="rotate(45 103 25)"/>
<circle cx="64" cy="72" r="44" fill="{W}" {LINE.replace('6"', '7"')}/>
<g stroke="{K}" stroke-width="5" stroke-linecap="round">
  <path d="M64 32 L64 40"/><path d="M104 72 L96 72"/><path d="M64 112 L64 104"/><path d="M24 72 L32 72"/>
</g>
<polygon points="70,36 44,78 60,78 52,110 86,64 69,64 78,36" fill="{D}" {LINE.replace('6"', '5"')}/>
''',
    # Sifu Pangda — 破竹 (Pò Zhú): the strike that splits bamboo.
    ("Sifu Pangda", "skill1"): f'''
<g transform="rotate(45 64 64)">
  <rect x="50" y="70" width="28" height="56" rx="7" fill="{M}" {LINE}/>
  <path d="M50 92 L78 92" stroke="{K}" stroke-width="6"/>
  <rect x="50" y="2" width="28" height="56" rx="7" fill="{M}" {LINE}/>
  <path d="M50 30 L78 30" stroke="{K}" stroke-width="6"/>
  <path d="M58 76 L58 118 M58 8 L58 50" stroke="{L}" stroke-width="4" stroke-linecap="round"/>
</g>
<polygon points="64,38 70,54 88,46 76,60 92,70 74,70 78,88 64,76 50,88 54,70 36,70 52,60 40,46 58,54"
         fill="{W}" {LINE.replace('6"', '5"')}/>
''',
    # Sifu Pangda — 独酌 (Dú Zhuó): drinking alone from his hulu.
    ("Sifu Pangda", "skill2"): f'''
<rect x="57" y="10" width="14" height="16" rx="3" fill="{D}" {LINE}/>
<circle cx="64" cy="44" r="19" fill="{L}" {LINE}/>
<circle cx="64" cy="90" r="30" fill="{L}" {LINE}/>
<rect x="48" y="60" width="32" height="10" rx="3" fill="{D}" {LINE.replace('6"', '5"')}/>
<ellipse cx="56" cy="38" rx="5" ry="7" fill="{W}"/>
<ellipse cx="52" cy="82" rx="7" ry="11" fill="{W}"/>
<path d="M80 66 C96 70 102 84 98 98" fill="none" stroke="{K}" stroke-width="5" stroke-linecap="round"/>
<path d="M94 98 L102 98 L104 112 L92 112 Z" fill="{M}" {LINE.replace('6"', '4"')}/>
<path d="M96 22 C100 30 104 34 100 40 C96 44 90 40 92 34 C93 30 95 28 96 22 Z" fill="{M}" {LINE.replace('6"', '4"')}/>
''',
}


def path_of(pid: str, slot: str) -> Path:
    return OUT / pid / "UI" / "Labels" / f"{slot}.svg"


def inks_of(text: str) -> set:
    return set(re.findall(r'#[0-9A-Fa-f]{6}', text))


def main(argv):
    check_only = "--check" in argv
    problems = []
    for (pid, slot), body in LABELS.items():
        text = svg(body)
        stray = {c.upper() for c in inks_of(text)} - {c.upper() for c in INKS}
        if stray:
            problems.append(f"{pid} {slot}: inks other than black and grey: {sorted(stray)}")
        if "<text" in text:
            problems.append(f"{pid} {slot}: a label has no letters (Godot does not draw SVG text)")
        p = path_of(pid, slot)
        if check_only:
            if not p.exists() or p.read_text(encoding="utf-8") != text:
                problems.append(f"{p.relative_to(REPO)} is missing or not what this script writes")
            continue
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(text, encoding="utf-8")
        print(f"wrote {p.relative_to(REPO)}")
    for q in problems:
        print("FAIL", q)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
