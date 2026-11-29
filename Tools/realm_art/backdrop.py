#!/usr/bin/env python3
"""A realm's backdrop as a LAYER SET: far to near, every feature on its own parallax layer.

The owner's method for every realm (2026-11-28): a concept picture is reviewed, then the image
model separates it — the background on its own, then each feature of it as a cut-out — and
"even in the background parallax is important, which means every feature needs to be
separated". This module is the code half: a realm's recipe (`vk_backdrop.py`) hands it the
cut-outs with their sizes and places **in metres**, and it writes

    Assets/Sprites/Tiles/<Realm>/Backdrop/<stem>.png + .tile.json   one Decoration tile per piece
    Assets/Sprites/Tiles/<Realm>/Backdrop/backdrop.json             the layer set, in metres
    Scripts/MapCreation/Data/TileSets/<Realm>BackdropTileSet.cs      the tiles' registry lines
    Docs/Art/Realms/<Realm>/layers/…jpg                              one preview per layer + the set composed

The map format already had everything a layer set needs (`MapLayerData`: role, parallax, loop,
auto-scroll, opacity; `MapParallaxLayer` draws it), so nothing in the engine changes: a layer
of the set is a map layer and a piece is a placed tile. `Tools/realm_maps/backdrops.py` reads
`backdrop.json` and lays the set behind any map of the realm.

Rules the set is built on (`Docs/Art/RealmRepaintPipeline.md` has the reasons):

* **Metres, not cells.** Sizes and places are metres. `common.write_manifest` takes 2 m modules
  (`M_PER_MODULE`) and writes 1 m cells, and the registry line takes metres, so the set does not
  know the grid. A size is a whole EVEN number of metres: the art tools and the map kit both
  compose on the 2 m module.
* **One vertical parallax for the whole set** (`PY`). Layers slide past each other sideways
  only; what was composed above the horizon stays above it at any camera height.
* **Overlap, never abut.** A piece that must meet another (far land on the horizon) reaches
  past the line and the nearer layer covers it; no two layers have to agree to the pixel.
* **A plate that fills the screen loops.** Sky and sea are made to repeat (`aikit.wrap`) and
  laid on looping layers, so no camera travel finds their edge. What is local — the sun's
  glow — is a piece of its own.
* **Places are on the START screen**: x from its left edge, y from the horizon (down is +).

Deterministic like everything in `aikit`: the same originals give the same bytes.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

import common as C

PX_PER_M = 64                         # the density map art is painted at (house rule, every realm)
M_PER_MODULE = C.CELL / PX_PER_M      # common.py counts 2 m modules; write_manifest writes 1 m cells
VIEW_M = (36.0, 20.25)                # one screen of the design view, in metres
PY = 0.04                             # the one vertical parallax of every backdrop layer
DOCS = C.REPO / "Docs" / "Art" / "Realms"


class Backdrop:
    """Collects a realm's layers and pieces, then writes them."""

    def __init__(self, realm_dir: str, set_id: str, code: str, class_name: str, horizon_m: float,
                 canvas_hex: str, provenance=None):
        self.realm_dir, self.set_id, self.code, self.class_name = realm_dir, set_id, code, class_name
        self.horizon_m = float(horizon_m)          # the horizon's height on the start screen, from its top
        self.canvas_hex = canvas_hex
        self.provenance = provenance or (lambda sheet: {})
        self.layers: list[dict] = []
        self.pieces: list[dict] = []

    def layer(self, name: str, px: float, loop_m: float = 0.0, drift_mps: float = 0.0, front: bool = False,
              opacity: float = 1.0):
        """A parallax layer. `px` is how far it follows the battlefield sideways (0 = fixed to
        the screen, 1 = moves with the ground, more = nearer than the fight). `loop_m` > 0 makes
        it repeat every that many metres; `drift_mps` slides it on its own (clouds). `front`
        puts it before the fighters (the map's closeview role)."""
        self.layers.append(dict(name=name, px=float(px), loop_m=float(loop_m), drift_mps=float(drift_mps),
                                front=bool(front), opacity=float(opacity)))
        return name

    def piece(self, tile: str, name: str, layer: str, img: np.ndarray, size_m, at_m, subject: str,
              sheet: str = "", density: int = PX_PER_M, colour: str | None = None, seen_from_m: float | None = None):
        """One feature. `img` is the RGBA cut-out already on its canvas (aspect = `size_m`);
        it is resampled to `density` px per metre (plates that fill the screen take 32).
        `at_m` = (x, y) of its top-left corner on the start screen: x from the left edge, y from
        the horizon. `seen_from_m` instead centres it on screen when the camera has travelled
        that many metres from the map's west wall (a far thing that appears later)."""
        w_m, h_m = size_m
        for v in (w_m, h_m):
            if v <= 0 or abs(v / 2.0 - round(v / 2.0)) > 1e-6:
                raise ValueError(f"{tile}: sizes are whole even metres (got {size_m}) — the art tools and the map kit compose on the 2 m module")
        W, H = int(round(w_m * density)), int(round(h_m * density))
        if img.shape[1] != W or img.shape[0] != H:
            img = np.clip(C.resize(img, W, H), 0.0, 1.0)
        if not any(l["name"] == layer for l in self.layers):
            raise ValueError(f"{tile}: no layer '{layer}'")
        self.pieces.append(dict(tile=tile, name=name, layer=layer, img=img, size_m=(float(w_m), float(h_m)),
                                at_m=(float(at_m[0]), float(at_m[1])), subject=subject, sheet=sheet,
                                colour=colour or self.canvas_hex, seen_from_m=seen_from_m,
                                stem=tile.split(".", 1)[1]))

    # ------------------------------------------------------------------ writing

    def export(self, brief: str):
        out_dir = C.TILES_ROOT / self.realm_dir / "Backdrop"
        out_dir.mkdir(parents=True, exist_ok=True)
        wanted = set()
        for p in self.pieces:
            path = out_dir / f"{p['stem']}.png"
            C.to_pil(p["img"]).save(path, optimize=True)
            wanted.update({path.name, path.name[:-4] + ".tile.json"})
            modules = (round(p["size_m"][0] / M_PER_MODULE), round(p["size_m"][1] / M_PER_MODULE))
            extra = dict(self.provenance(p["sheet"]), tileSet=self.set_id,
                         sizeMeters={"w": p["size_m"][0], "h": p["size_m"][1]},
                         backdropLayer=p["layer"], pipeline="Tools/realm_art/backdrop.py")
            C.write_manifest(path, p["tile"], p["name"], "Decoration", modules[0], modules[1],
                             brief + " SUBJECT: " + p["subject"], fill=True, extra=extra)
            print(f"  {p['tile']:26s} {p['img'].shape[1]}x{p['img'].shape[0]}  {p['size_m'][0]:g} x {p['size_m'][1]:g} m  [{p['layer']}]")
        for stale in sorted(out_dir.glob("*")):          # a piece that left the recipe leaves the folder
            if stale.suffix in (".png", ".json") and stale.name not in wanted and stale.name != "backdrop.json":
                stale.unlink()
                Path(str(stale) + ".import").unlink(missing_ok=True)
        data = {
            "about": "A backdrop layer set, far to near (Tools/realm_art/backdrop.py wrote it; Tools/realm_maps/backdrops.py lays it). Metres; places are on the start screen, x from its left edge, y from the horizon (down is +).",
            "realm": self.realm_dir, "tileSet": self.set_id, "canvas": self.canvas_hex,
            "viewMeters": list(VIEW_M), "horizonMeters": self.horizon_m, "parallaxY": PY,
            "layers": [dict(name=l["name"], parallaxX=l["px"], loopMeters=l["loop_m"], driftMetersPerSecond=l["drift_mps"],
                            front=l["front"], opacity=l["opacity"],
                            pieces=[dict(tile=p["tile"], sizeMeters=list(p["size_m"]), atMeters=list(p["at_m"]),
                                         **({"seenFromMeters": p["seen_from_m"]} if p["seen_from_m"] is not None else {}))
                                    for p in self.pieces if p["layer"] == l["name"]])
                       for l in self.layers],
        }
        (out_dir / "backdrop.json").write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
        self._write_registry()
        return data

    def _write_registry(self):
        """The tiles' registry lines, as a generated C# file: sizes stay in metres there too
        (`RealmTiles.Backdrop` divides by `MapGrid.MetersPerCell`)."""
        rows = []
        for p in self.pieces:
            rows.append('        yield return RealmTiles.Backdrop(Set, Dir, "%s", "%s", %gf, %gf, "%s", "%s");'
                        % (p["tile"], p["name"].replace('"', "'"), p["size_m"][0], p["size_m"][1], p["colour"], p["stem"]))
        text = f"""namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The {self.realm_dir} backdrop's layer set: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage). WRITTEN BY
/// `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand; change the
/// recipe and run it. Sizes are metres. Which layer each piece lies on, its parallax and its
/// place are in `Assets/Sprites/Tiles/{self.realm_dir}/Backdrop/backdrop.json`, which
/// `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class {self.class_name}
{{
    private const string Set = TileSets.{self.realm_dir};
    private const string Dir = "{self.realm_dir}";

    public static IEnumerable<TileDef> Defs()
    {{
{chr(10).join(rows) if rows else "        yield break;"}
    }}
}}
"""
        path = C.REPO / "Scripts" / "MapCreation" / "Data" / "TileSets" / f"{self.class_name}.cs"
        path.write_text(text, encoding="utf-8")

    # ------------------------------------------------------------------ looking

    def compose(self, camera_m: float = 0.0, scale: int = 32, only=None) -> np.ndarray:
        """The set as the start screen shows it (RGB, `scale` px per metre), or as it looks
        after the camera has travelled `camera_m` metres east. `only` limits it to some layers."""
        W, H = int(VIEW_M[0] * scale), int(VIEW_M[1] * scale)
        rgb = np.array([int(self.canvas_hex[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], np.float32)
        out = np.tile(rgb[None, None, :], (H, W, 1))
        for l in self.layers:
            if only is not None and l["name"] not in only:
                continue
            shift = -camera_m * l["px"]
            for p in (q for q in self.pieces if q["layer"] == l["name"]):
                w, h = int(round(p["size_m"][0] * scale)), int(round(p["size_m"][1] * scale))
                img = np.clip(C.resize(p["img"], w, h), 0.0, 1.0)
                x0 = p["at_m"][0] if p["seen_from_m"] is None else p["seen_from_m"] * l["px"] + (VIEW_M[0] - p["size_m"][0]) / 2.0
                x = int(round((x0 + shift) * scale))
                y = int(round((self.horizon_m + p["at_m"][1]) * scale))
                xs = [x]
                if l["loop_m"] > 0:
                    period = int(round(l["loop_m"] * scale))
                    xs = range(x % period - period, W, period)
                for xx in xs:
                    _over(out, img, xx, y, l["opacity"])
        return out

    def previews(self, camera_stops=(0.0, 30.0, 60.0)):
        """`layers/NN_<layer>.jpg` (each layer alone, on the canvas colour), `layer_set.jpg`
        (the set composed) and `layer_set_travel.jpg` (the same screen after the camera has
        travelled — the layers slide apart)."""
        folder = DOCS / self.realm_dir / "layers"
        folder.mkdir(parents=True, exist_ok=True)
        for old in folder.glob("[0-9][0-9]_*.jpg"):
            old.unlink()
        written = []
        for i, l in enumerate(self.layers):
            name = "%02d_%s.jpg" % (i + 1, l["name"].lower().replace(" ", "_").replace("'", ""))
            _save_jpg(self.compose(only={l["name"]}), folder / name)
            written.append(name)
        _save_jpg(self.compose(), folder / "layer_set.jpg")
        frames = [self.compose(camera_m=c, scale=16) for c in camera_stops]
        _save_jpg(np.concatenate(frames, axis=0), folder / "layer_set_travel.jpg")
        return written


def _over(dst: np.ndarray, src: np.ndarray, x: int, y: int, opacity: float = 1.0) -> None:
    h, w = src.shape[:2]
    H, W = dst.shape[:2]
    x0, y0, x1, y1 = max(x, 0), max(y, 0), min(x + w, W), min(y + h, H)
    if x0 >= x1 or y0 >= y1:
        return
    part = src[y0 - y:y1 - y, x0 - x:x1 - x]
    a = part[..., 3:4] * opacity
    dst[y0:y1, x0:x1] = dst[y0:y1, x0:x1] * (1.0 - a) + part[..., :3] * a


def _save_jpg(rgb: np.ndarray, path: Path) -> None:
    Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), "RGB").save(path, "JPEG", quality=88, optimize=True)


# ------------------------------------------------------------------------ canvases

def on_canvas(cut: np.ndarray, size_m, mode: str = "base", density: int = PX_PER_M, margin_m: float = 0.0) -> np.ndarray:
    """A cut-out on a canvas of `size_m` metres at `density` px per metre.

    base    stands on the canvas's bottom edge, centred: land with a level waterline.
    centre  floats in the middle: a cloud, the sun.
    fill    stretched to the canvas: a plate.
    """
    W, H = int(round(size_m[0] * density)), int(round(size_m[1] * density))
    ch, cw = cut.shape[:2]
    if mode == "fill":
        return np.clip(C.resize(cut, W, H), 0.0, 1.0)
    m = int(round(margin_m * density))
    s = min((W - 2 * m) / cw, (H - (m if mode == "base" else 2 * m)) / ch)
    nw, nh = max(1, int(round(cw * s))), max(1, int(round(ch * s)))
    canvas = C.new(H, W)
    x = (W - nw) // 2
    y = H - nh if mode == "base" else (H - nh) // 2
    canvas[y:y + nh, x:x + nw] = np.clip(C.resize(cut, nw, nh), 0.0, 1.0)
    return canvas


def opaque(rgb: np.ndarray) -> np.ndarray:
    """An RGB plate as RGBA."""
    return np.dstack([rgb[..., :3], np.ones(rgb.shape[:2], np.float32)]).astype(np.float32)


def fade(img: np.ndarray, top_m: float = 0.0, bottom_m: float = 0.0, density: int = PX_PER_M) -> np.ndarray:
    """Fade a plate's alpha out over its top and/or bottom edge, so it melts into what is
    behind it (a sky into the canvas colour, a far strip of sea into the sky's glow)."""
    out = img.copy()
    h = out.shape[0]
    ramp = np.ones(h, np.float32)
    t, b = int(round(top_m * density)), int(round(bottom_m * density))
    if t > 0:
        ramp[:t] *= C.smoothstep(0.0, 1.0, np.arange(t, dtype=np.float32) / t)
    if b > 0:
        ramp[h - b:] *= C.smoothstep(0.0, 1.0, np.arange(b, dtype=np.float32)[::-1] / b)
    out[..., 3] *= ramp[:, None]
    return out
