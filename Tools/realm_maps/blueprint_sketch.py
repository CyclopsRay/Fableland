#!/usr/bin/env python3
"""Draws the design blueprints of a realm's map pool as SVG sketches (and PNG, when
`rsvg-convert` is installed).

    python3 Tools/realm_maps/blueprint_sketch.py [Docs/VanillaKingdomMaps/blueprints.json] [--png]

Reads the blueprint file (metres: x from the west edge, h above the main floor, up is +) and
writes one `<id>.svg` per map next to it under `sketches/`. A sketch is a reading aid for the
design (`Docs/VanillaKingdomMaps.gdd`), not the map: what you can stand on is green, solid is
stone, soft volumes are dashed leaf-green, water blue, hazards orange, screens violet, moving
things carry their motion in small type. Markers: spawn (blue), respawn (light blue), crab nest
(red), gull nest (grey), claim (gold star), protect (shield), destroy (cross), boss perch
(violet, numbered).
"""
import json
import math
import os
import shutil
import subprocess
import sys
from xml.sax.saxutils import escape

PX = 12          # pixels per metre in the sketch
MARGIN_TOP = 58  # title band
MARGIN = 14

COL = {
    "sky": "#FBE9E4", "ground": "#E8CFA2", "ground_edge": "#9C7B54",
    "solid": "#B9A58C", "solid_edge": "#5E5045",
    "oneway": "#2E8B57", "standable": "#1E7A4C",
    "soft": "#7FB77E", "water": "#69B7C9", "hazard": "#E8743B",
    "screen": "#8E6CC4", "deco": "#9A8F86", "grid": "#E9D9D2", "grid_major": "#D9C2B8",
    "note": "#C0392B", "path": "#4A6FA5", "text": "#3B2F2F",
}


def fmt(v):
    return f"{v:.1f}".rstrip("0").rstrip(".")


class Sketch:
    def __init__(self, m):
        self.m = m
        self.w_m, self.h_m = m["size"]
        self.bottom = m["bottom"]
        self.top = self.bottom + self.h_m
        self.W = self.w_m * PX + 2 * MARGIN
        self.H = self.h_m * PX + MARGIN_TOP + MARGIN + 46
        self.out = []

    # metres -> svg pixels
    def X(self, x):
        return MARGIN + x * PX

    def Y(self, h):
        return MARGIN_TOP + (self.top - h) * PX

    def pts(self, pts):
        return " ".join(f"{self.X(x):.1f},{self.Y(h):.1f}" for x, h in pts)

    def add(self, s):
        self.out.append(s)

    def text(self, x, y, s, size=9, anchor="start", color=None, weight="normal"):
        self.add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" text-anchor="{anchor}" '
                 f'font-family="Helvetica, Arial, sans-serif" fill="{color or COL["text"]}" '
                 f'font-weight="{weight}">{escape(s)}</text>')

    def label_at(self, x, h, s, dy=-3, size=8):
        self.text(self.X(x), self.Y(h) + dy, s, size=size, anchor="middle")

    def draw(self):
        m = self.m
        self.add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{self.W}" height="{self.H}" '
                 f'viewBox="0 0 {self.W} {self.H}">')
        self.add('<defs><pattern id="hatch" width="6" height="6" patternUnits="userSpaceOnUse" '
                 'patternTransform="rotate(45)"><line x1="0" y1="0" x2="0" y2="6" '
                 f'stroke="{COL["screen"]}" stroke-width="2" opacity="0.55"/></pattern>'
                 '<marker id="arr" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" '
                 'markerHeight="6" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" '
                 f'fill="{COL["path"]}"/></marker></defs>')
        self.add(f'<rect x="0" y="0" width="{self.W}" height="{self.H}" fill="#FFFFFF"/>')
        self.add(f'<rect x="{self.X(0)}" y="{self.Y(self.top)}" width="{self.w_m * PX}" '
                 f'height="{self.h_m * PX}" fill="{COL["sky"]}"/>')
        # grid: 1 m faint, 6 m (a clean jump) stronger with labels
        for x in range(0, int(self.w_m) + 1):
            major = x % 6 == 0
            if not major and x % 2:
                continue
            self.add(f'<line x1="{self.X(x)}" y1="{self.Y(self.top)}" x2="{self.X(x)}" '
                     f'y2="{self.Y(self.bottom)}" stroke="{COL["grid_major" if major else "grid"]}" '
                     f'stroke-width="{0.8 if major else 0.5}"/>')
            if major:
                self.text(self.X(x), self.Y(self.bottom) + 11, f"{x}", size=8, anchor="middle")
        for h in range(math.ceil(self.bottom), int(self.top) + 1):
            major = h % 6 == 0
            if not major and h % 2:
                continue
            self.add(f'<line x1="{self.X(0)}" y1="{self.Y(h)}" x2="{self.X(self.w_m)}" '
                     f'y2="{self.Y(h)}" stroke="{COL["grid_major" if major else "grid"]}" '
                     f'stroke-width="{0.8 if major else 0.5}"/>')
            if major:
                self.text(self.X(0) - 3, self.Y(h) + 3, f"{h}", size=8, anchor="end")
        # title
        title = f'{m.get("code", "")} · {m["name"]} — “{m.get("language", "")}”'
        self.text(MARGIN, 20, title, size=15, weight="bold")
        foes = m.get("foes", {})
        sub = (f'{m.get("tier", "")} · {m.get("band", "")} · {fmt(self.w_m)} × {fmt(self.h_m)} m · '
               f'crab {foes.get("crab", "?")} / gull {foes.get("gull", "?")}')
        for ev in m.get("events", []):
            if ev.get("type") == "tsunami":
                sub += (f' · tsunami after {ev["calmSeconds"]} s of calm (from the {ev["from"]}), '
                        f'safe above {fmt(ev["safeAboveH"])} m')
        self.text(MARGIN, 38, sub, size=10)

        order = ["water", "ground", "deco", "solid", "soft", "screen", "hazard", "interactive", "rotor", "oneway",
                 "note-line", "spawn", "respawn", "nest", "goal", "perch"]
        items = sorted(m["items"], key=lambda it: order.index(it["t"]) if it["t"] in order else 99)
        for it in items:
            getattr(self, "d_" + it["t"].replace("-", "_"), self.d_unknown)(it)
        self.legend()
        self.add("</svg>")
        return "\n".join(self.out)

    # ── items ────────────────────────────────────────────────────────────────────────────
    def d_unknown(self, it):
        pass

    def shape(self, it, fill, stroke, width=1.0, dash=None, opacity=1.0):
        d = f' stroke-dasharray="{dash}"' if dash else ""
        common = f'fill="{fill}" stroke="{stroke}" stroke-width="{width}" opacity="{opacity}"{d}'
        if "rect" in it:
            x0, h0, x1, h1 = it["rect"]
            self.add(f'<rect x="{self.X(x0):.1f}" y="{self.Y(h1):.1f}" width="{(x1 - x0) * PX:.1f}" '
                     f'height="{(h1 - h0) * PX:.1f}" {common}/>')
            return (x0 + x1) / 2, h1
        if "ellipse" in it:
            cx, ch, rx, rh = it["ellipse"]
            self.add(f'<ellipse cx="{self.X(cx):.1f}" cy="{self.Y(ch):.1f}" rx="{rx * PX:.1f}" '
                     f'ry="{rh * PX:.1f}" {common}/>')
            return cx, ch + rh
        if "arc" in it:  # a half-ellipse dome standing on (cx, base): [cx, base, rx, rise]
            cx, base, rx, rise = it["arc"]
            x0, x1 = self.X(cx - rx), self.X(cx + rx)
            y = self.Y(base)
            self.add(f'<path d="M{x0:.1f},{y:.1f} A{rx * PX:.1f},{rise * PX:.1f} 0 0 1 {x1:.1f},{y:.1f} Z" {common}/>')
            return cx, base + rise
        if "pts" in it:
            self.add(f'<polygon points="{self.pts(it["pts"])}" {common}/>')
            xs = [p[0] for p in it["pts"]]
            return sum(xs) / len(xs), max(p[1] for p in it["pts"])
        return None

    def caption(self, it, at, extra=None):
        bits = [it.get("label")] if it.get("label") else []
        if extra:
            bits.append(extra)
        if at and bits:
            self.label_at(at[0], at[1], " · ".join(bits))

    def d_ground(self, it):
        pts = it["pts"]
        poly = [(pts[0][0], self.bottom)] + [tuple(p) for p in pts] + [(pts[-1][0], self.bottom)]
        self.add(f'<polygon points="{self.pts(poly)}" fill="{COL["ground"]}" stroke="none"/>')
        self.add(f'<polyline points="{self.pts(pts)}" fill="none" stroke="{COL["ground_edge"]}" '
                 'stroke-width="2.2"/>')

    def d_water(self, it):
        at = self.shape(it, COL["water"], COL["water"], 1, opacity=0.55)
        self.caption(it, (at[0], at[1] - 1.2) if at else None)

    def d_solid(self, it):
        at = self.shape(it, COL["solid"], COL["solid_edge"], 1.2)
        self.caption(it, at)

    def d_deco(self, it):
        at = self.shape(it, "none", COL["deco"], 1.0, dash="3,2")
        self.caption(it, at)

    def d_soft(self, it):
        at = self.shape(it, COL["soft"], "#3F7D3E", 1.0, dash="4,2", opacity=0.6)
        self.caption(it, at, it.get("behaviour"))

    def d_screen(self, it):
        at = self.shape(it, "url(#hatch)", COL["screen"], 1.0)
        if it.get("label") and it["label"] != "post":
            self.caption(it, at)

    def d_hazard(self, it):
        at = self.shape(it, COL["hazard"], "#A3431B", 1.2, opacity=0.85)
        self.caption(it, at)

    def d_interactive(self, it):
        at = self.shape(it, "#F2C230", "#8A6A00", 1.4, opacity=0.9)
        self.caption(it, at)

    def d_oneway(self, it):
        line = it["line"]
        moving = "motion" in it or "path" in it
        self.add(f'<polyline points="{self.pts(line)}" fill="none" stroke="{COL["standable"]}" '
                 f'stroke-width="3.2" stroke-linecap="round"'
                 f'{" stroke-dasharray=\"6,3\"" if moving else ""}/>')
        if "path" in it:
            self.add(f'<polyline points="{self.pts(it["path"])}" fill="none" stroke="{COL["path"]}" '
                     'stroke-width="1.2" stroke-dasharray="4,3" marker-end="url(#arr)" marker-start="url(#arr)"/>')
        mid = line[len(line) // 2] if len(line) % 2 else (
            ((line[0][0] + line[-1][0]) / 2, max(p[1] for p in line)))
        txt = [it.get("label")] if it.get("label") else []
        if it.get("motion"):
            txt.append(it["motion"])
        if it.get("behaviour"):
            txt.append(it["behaviour"])
        if txt:
            self.label_at(mid[0], mid[1], " · ".join(txt), dy=-5, size=7.5)

    def d_rotor(self, it):
        cx, ch = it["hub"]
        r0, r1 = it["r"]
        w = it["width"]
        self.add(f'<circle cx="{self.X(cx):.1f}" cy="{self.Y(ch):.1f}" r="{r1 * PX:.1f}" fill="none" '
                 f'stroke="{COL["path"]}" stroke-width="1" stroke-dasharray="5,4"/>')
        for i in range(it["blades"]):
            a = math.radians(45 + i * 360 / it["blades"])
            ux, uh = math.cos(a), math.sin(a)
            px, ph = -uh, ux
            quad = [(cx + ux * r0 + px * w / 2, ch + uh * r0 + ph * w / 2),
                    (cx + ux * r1 + px * w / 2, ch + uh * r1 + ph * w / 2),
                    (cx + ux * r1 - px * w / 2, ch + uh * r1 - ph * w / 2),
                    (cx + ux * r0 - px * w / 2, ch + uh * r0 - ph * w / 2)]
            self.add(f'<polygon points="{self.pts(quad)}" fill="{COL["soft"]}" stroke="#3F7D3E" '
                     'stroke-width="1" stroke-dasharray="4,2" opacity="0.6"/>')
            for att in it.get("attach", []):
                ra = att["r"]
                self.star(cx + ux * ra, ch + uh * ra, 6)
        self.add(f'<circle cx="{self.X(cx):.1f}" cy="{self.Y(ch):.1f}" r="4" fill="{COL["solid_edge"]}"/>')
        # direction arrow on the rim
        a0, a1 = math.radians(100), math.radians(70)
        if it.get("degPerSec", 0) > 0:
            a0, a1 = a1, a0
        rr = r1 + 0.8
        self.add(f'<path d="M{self.X(cx + rr * math.cos(a0)):.1f},{self.Y(ch + rr * math.sin(a0)):.1f} '
                 f'A{rr * PX:.1f},{rr * PX:.1f} 0 0 {1 if it.get("degPerSec", 0) < 0 else 0} '
                 f'{self.X(cx + rr * math.cos(a1)):.1f},{self.Y(ch + rr * math.sin(a1)):.1f}" fill="none" '
                 f'stroke="{COL["path"]}" stroke-width="1.6" marker-end="url(#arr)"/>')
        self.label_at(cx, ch + r1 + 1.6, f'{it.get("label", "rotor")} · {abs(it.get("degPerSec", 0))}°/s', size=8)

    def d_note_line(self, it):
        self.add(f'<polyline points="{self.pts(it["line"])}" fill="none" stroke="{COL["note"]}" '
                 'stroke-width="1.2" stroke-dasharray="7,4"/>')
        x, h = it["line"][-1]
        self.text(self.X(x) - 4, self.Y(h) - 4, it.get("label", ""), size=8, anchor="end", color=COL["note"])

    # ── markers ──────────────────────────────────────────────────────────────────────────
    def star(self, x, h, r):
        cx, cy = self.X(x), self.Y(h) - r
        pts = []
        for i in range(10):
            a = math.radians(-90 + i * 36)
            rr = r if i % 2 == 0 else r * 0.45
            pts.append(f"{cx + rr * math.cos(a):.1f},{cy + rr * math.sin(a):.1f}")
        self.add(f'<polygon points="{" ".join(pts)}" fill="#F2C230" stroke="#8A6A00" stroke-width="0.8"/>')

    def d_spawn(self, it):
        x, h = it["at"]
        cx, cy = self.X(x), self.Y(h)
        self.add(f'<polygon points="{cx - 6},{cy} {cx + 6},{cy} {cx},{cy - 14}" fill="#2F6DB5" stroke="#173B66"/>')
        self.text(cx, cy - 17, "spawn", size=8, anchor="middle", color="#173B66")

    def d_respawn(self, it):
        x, h = it["at"]
        cx, cy = self.X(x), self.Y(h)
        self.add(f'<polygon points="{cx - 4},{cy} {cx + 4},{cy} {cx},{cy - 10}" fill="#8FB8E6" stroke="#2F6DB5"/>')

    def d_nest(self, it):
        x, h = it["at"]
        cx, cy = self.X(x), self.Y(h) - 5
        crab = it["foe"] == "crab"
        self.add(f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="5" fill="{"#D64541" if crab else "#7F8C8D"}" '
                 'stroke="#FFFFFF" stroke-width="1"/>')
        self.text(cx, cy + 3, "C" if crab else "G", size=7, anchor="middle", color="#FFFFFF", weight="bold")

    def d_goal(self, it):
        x, h = it["at"]
        modes = it["for"]
        if "claim" in modes:
            self.star(x, h, 6)
        if "protect" in modes:
            cx, cy = self.X(x) + (9 if "claim" in modes else 0), self.Y(h) - 7
            self.add(f'<path d="M{cx - 5},{cy - 5} L{cx + 5},{cy - 5} L{cx + 5},{cy} Q{cx},{cy + 7} {cx - 5},{cy} Z" '
                     'fill="#3C9D9B" stroke="#1F5554" stroke-width="0.8"/>')
        if "destroy" in modes:
            cx, cy = self.X(x), self.Y(h) - 5
            self.add(f'<path d="M{cx - 4},{cy - 4} L{cx + 4},{cy + 4} M{cx + 4},{cy - 4} L{cx - 4},{cy + 4}" '
                     'stroke="#B03A2E" stroke-width="2.2"/>')

    def d_perch(self, it):
        x, h = it["at"]
        cx, cy = self.X(x), self.Y(h) - 8
        self.add(f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="7" fill="#6C3483" stroke="#FFFFFF"/>')
        self.text(cx, cy + 3, f'P{it["order"]}', size=8, anchor="middle", color="#FFFFFF", weight="bold")

    def legend(self):
        y = self.H - 26
        x = MARGIN
        entries = [("standable (one-way)", COL["standable"], "line"), ("solid", COL["solid"], "box"),
                   ("soft volume", COL["soft"], "box"), ("water", COL["water"], "box"),
                   ("hazard", COL["hazard"], "box"), ("screen", COL["screen"], "box"),
                   ("interactive", "#F2C230", "box"), ("art only", COL["deco"], "dash")]
        for name, color, kind in entries:
            if kind == "line":
                self.add(f'<line x1="{x}" y1="{y - 3}" x2="{x + 14}" y2="{y - 3}" stroke="{color}" stroke-width="3"/>')
            elif kind == "dash":
                self.add(f'<rect x="{x}" y="{y - 8}" width="14" height="9" fill="none" stroke="{color}" stroke-dasharray="3,2"/>')
            else:
                self.add(f'<rect x="{x}" y="{y - 8}" width="14" height="9" fill="{color}" opacity="0.8"/>')
            self.text(x + 18, y, name, size=8)
            x += 18 + len(name) * 4.6 + 12
        self.text(MARGIN, y + 15, "star = claim · shield = protect · red x = destroy · C / G = crab / gull nest · "
                  "P1, P2 = boss perches · triangles = spawn, respawn · dashed line = moves · "
                  "grid 1 m, labels every 6 m (a clean jump)", size=8)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    src = args[0] if args else "Docs/VanillaKingdomMaps/blueprints.json"
    data = json.load(open(src))
    out_dir = os.path.join(os.path.dirname(src), "sketches")
    os.makedirs(out_dir, exist_ok=True)
    png = "--png" in sys.argv and shutil.which("rsvg-convert")
    for m in data["maps"]:
        svg = Sketch(m).draw()
        path = os.path.join(out_dir, m["id"] + ".svg")
        with open(path, "w") as f:
            f.write(svg)
        print(path)
        if png:
            subprocess.run(["rsvg-convert", "-z", "2", "-o", path[:-4] + ".png", path], check=True)


if __name__ == "__main__":
    main()
