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

**One set per area (v0.12.26, vk-kit).** A realm has more than one concept — a beach, a town,
a castle — and each is its own layer set: `Backdrop(..., area="Castle")` writes under
`Backdrop/Castle/` (the json, the pieces, a registry class of its own), and
`backdrops.lay(m, realm, area="Castle")` lays it. Without `area` the set is the realm's one
set, as before. A set may also carry **kit pieces** (`kit_piece`): parts of the playable
structure that move with the battlefield (a parapet module, an arcade, a tower). They are
exported, sidecar'd and registered like any piece, but `backdrops.lay` does not lay them: the
map builder places them in map coordinates, because they must meet the ground to the pixel.
`extra_defs` takes registry lines for tiles the recipe writes itself (a ground, a platform),
so one generated class holds the whole area.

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


def sun_share(img: np.ndarray, top: float, height_m: float, band_m: float = 2.5) -> float:
    """Where the low sun stands across a sky plate, as a share of its width: the middle of the brightest columns
    in the band of sky just above the horizon (`top`, a share of the plate's height). The generated sea
    (`WaterFx` ocean) lays the sun's path under it."""
    H, W = img.shape[:2]
    y1 = int(round(top * H))
    y0 = max(0, int(round(y1 - band_m / height_m * H)))
    col = (img[y0:y1, :, :3] @ np.array([0.3, 0.59, 0.11], np.float32)).mean(axis=0)
    k = max(3, W // 200)
    col = np.convolve(col, np.ones(k) / k, mode="same")
    weight = np.clip(col - (col.max() - 0.25 * (col.max() - np.median(col))), 0.0, None)
    return float((weight * np.arange(W)).sum() / weight.sum() / W)


def ocean_fx(piece: dict) -> str:
    """The generated sea's settings for a sky-and-sea plate: the horizon and the sun's place, from the plate."""
    top = -piece["at_m"][1] / piece["size_m"][1]
    return "ocean top=%.4f sun=%.4f" % (top, sun_share(piece["img"], top, piece["size_m"][1]))


class Backdrop:
    """Collects a realm's layers and pieces, then writes them."""

    def __init__(self, realm_dir: str, set_id: str, code: str, class_name: str, horizon_m: float,
                 canvas_hex: str, provenance=None, area: str | None = None, set_const: str | None = None):
        self.realm_dir, self.set_id, self.code, self.class_name = realm_dir, set_id, code, class_name
        # the `TileSets` constant the tiles belong to — the realm's own (its folder's name) unless a
        # district of it has a set of its own (the Kingdom of Horror's castle: `HollowCastle`)
        self.set_const = set_const or realm_dir
        self.horizon_m = float(horizon_m)          # the horizon's height on the start screen, from its top
        self.canvas_hex = canvas_hex
        self.provenance = provenance or (lambda sheet: {})
        self.area = area                           # None: the realm's one set; else a folder of its own
        self.layers: list[dict] = []
        self.pieces: list[dict] = []
        self.kit: list[dict] = []                  # pieces the map builder places (not laid by backdrops.lay)
        self.extra_defs: list[str] = []            # registry lines for tiles the recipe writes itself
        self.extra: dict = {}                      # more for the map builder, written into backdrop.json (ledges)

    @property
    def folder(self) -> Path:
        base = C.TILES_ROOT / self.realm_dir / "Backdrop"
        return base / self.area if self.area else base

    def _stem(self, tile: str) -> str:
        """The sprite's path under `Backdrop/` as the registry names it ("Castle/sky")."""
        name = tile.split(".", 1)[1]
        return f"{self.area}/{name}" if self.area else name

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
              sheet: str = "", density: int = PX_PER_M, colour: str | None = None, seen_from_m: float | None = None,
              fx: str | None = None):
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
                                file=tile.split(".", 1)[1], stem=self._stem(tile), fx=fx))

    def kit_piece(self, tile: str, name: str, img: np.ndarray, size_m, frame_m, subject: str, sheet: str = "",
                  colour: str | None = None, density: int = PX_PER_M, fx: str | None = None, **meta):
        """A piece of the playable structure that moves with the battlefield (parallax 1): a
        parapet module, an arcade, a tower. `frame_m` = (x, y) of its top-left corner in the
        concept's frame: x from the frame's left edge, y from the WALKING LINE (up is
        negative). It is exported and registered like a layer piece; the map builder places it
        (`backdrop.json` lists it under "kit", with `meta` — a module's period, its phase)."""
        w_m, h_m = size_m
        for v in (w_m, h_m):
            if v <= 0 or abs(v / 2.0 - round(v / 2.0)) > 1e-6:
                raise ValueError(f"{tile}: sizes are whole even metres (got {size_m})")
        W, H = int(round(w_m * density)), int(round(h_m * density))
        if img.shape[1] != W or img.shape[0] != H:
            img = np.clip(C.resize(img, W, H), 0.0, 1.0)
        self.kit.append(dict(tile=tile, name=name, img=img, size_m=(float(w_m), float(h_m)),
                             frame_m=(float(frame_m[0]), float(frame_m[1])), subject=subject, sheet=sheet,
                             colour=colour or self.canvas_hex, file=tile.split(".", 1)[1], stem=self._stem(tile),
                             meta=meta, fx=fx))

    # ------------------------------------------------------------------ writing

    def export(self, brief: str, keep=()):
        """Write every piece (PNG + sidecar), `backdrop.json` and the registry class. `keep`
        names further files in the folder that the recipe wrote itself and must survive the
        clean-up of pieces that left the recipe."""
        out_dir = self.folder
        out_dir.mkdir(parents=True, exist_ok=True)
        wanted = set(keep) | {"backdrop.json"}
        for p in self.pieces + self.kit:
            path = out_dir / f"{p['file']}.png"
            C.to_pil(p["img"]).save(path, optimize=True)
            wanted.update({path.name, path.name[:-4] + ".tile.json"})
            modules = (round(p["size_m"][0] / M_PER_MODULE), round(p["size_m"][1] / M_PER_MODULE))
            extra = dict(self.provenance(p["sheet"]), tileSet=self.set_id,
                         sizeMeters={"w": p["size_m"][0], "h": p["size_m"][1]},
                         backdropLayer=p.get("layer", "kit"), pipeline="Tools/realm_art/backdrop.py")
            if self.area:
                extra["backdropArea"] = self.area
            C.write_manifest(path, p["tile"], p["name"], "Decoration", modules[0], modules[1],
                             brief + " SUBJECT: " + p["subject"], fill=True, extra=extra)
            print(f"  {p['tile']:30s} {p['img'].shape[1]}x{p['img'].shape[0]}  {p['size_m'][0]:g} x {p['size_m'][1]:g} m  [{p.get('layer', 'kit')}]")
        for stale in sorted(out_dir.glob("*")):          # a piece that left the recipe leaves the folder
            if stale.is_file() and stale.suffix in (".png", ".json") and stale.name not in wanted:
                stale.unlink()
                Path(str(stale) + ".import").unlink(missing_ok=True)
        data = {
            "about": "A backdrop layer set, far to near (Tools/realm_art/backdrop.py wrote it; Tools/realm_maps/backdrops.py lays it). Metres; places are on the start screen, x from its left edge, y from the horizon (down is +). Kit pieces move with the battlefield and are placed by the map builder: x from the concept frame's left edge, y from the walking line (up is -).",
            "realm": self.realm_dir, "area": self.area, "tileSet": self.set_id, "canvas": self.canvas_hex,
            "viewMeters": list(VIEW_M), "horizonMeters": self.horizon_m, "parallaxY": PY,
            "layers": [dict(name=l["name"], parallaxX=l["px"], loopMeters=l["loop_m"], driftMetersPerSecond=l["drift_mps"],
                            front=l["front"], opacity=l["opacity"],
                            pieces=[dict(tile=p["tile"], sizeMeters=list(p["size_m"]), atMeters=list(p["at_m"]),
                                         **({"seenFromMeters": p["seen_from_m"]} if p["seen_from_m"] is not None else {}),
                                         **({"waterFx": p["fx"]} if p.get("fx") else {}))
                                    for p in self.pieces if p["layer"] == l["name"]])
                       for l in self.layers],
            "kit": [dict(tile=k["tile"], sizeMeters=list(k["size_m"]), frameMeters=list(k["frame_m"]),
                         **({"waterFx": k["fx"]} if k.get("fx") else {}), **k["meta"])
                    for k in self.kit],
        }
        data.update(self.extra)
        (out_dir / "backdrop.json").write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
        self._write_registry()
        return data

    def _write_registry(self):
        """The tiles' registry lines, as a generated C# file: sizes stay in metres there too
        (`RealmTiles.Backdrop` divides by `MapGrid.MetersPerCell`)."""
        rows = []
        for p in self.pieces + self.kit:
            fx = (', "%s"' % p["fx"]) if p.get("fx") else ""
            rows.append('        yield return RealmTiles.Backdrop(Set, Dir, "%s", "%s", %gf, %gf, "%s", "%s"%s);'
                        % (p["tile"], p["name"].replace('"', "'"), p["size_m"][0], p["size_m"][1], p["colour"], p["stem"], fx))
        rows += ["        " + line for line in self.extra_defs]
        where = f"Backdrop/{self.area}/" if self.area else "Backdrop/"
        what = (f"the {self.area} area's layer set and kit" if self.area else "the backdrop's layer set")
        text = f"""namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The {self.realm_dir} {what}: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/{self.realm_dir}/{where}backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class {self.class_name}
{{
    private const string Set = TileSets.{self.set_const};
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

    def compose(self, camera_m: float = 0.0, scale: int = 32, only=None, walk_m: float | None = None) -> np.ndarray:
        """The set as the start screen shows it (RGB, `scale` px per metre), or as it looks
        after the camera has travelled `camera_m` metres east. `only` limits it to some layers.
        With `walk_m` (the walking line's height on the start screen) the kit pieces are drawn
        too, at parallax 1 between the far layers and the front ones, as the frame placed them."""
        W, H = int(VIEW_M[0] * scale), int(VIEW_M[1] * scale)
        rgb = np.array([int(self.canvas_hex[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], np.float32)
        out = np.tile(rgb[None, None, :], (H, W, 1))
        kit_drawn = walk_m is None or only is not None
        for l in self.layers:
            if only is not None and l["name"] not in only:
                continue
            if l["front"] and not kit_drawn:
                self._compose_kit(out, camera_m, scale, walk_m)
                kit_drawn = True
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
        if not kit_drawn:
            self._compose_kit(out, camera_m, scale, walk_m)
        return out

    def _compose_kit(self, out: np.ndarray, camera_m: float, scale: int, walk_m: float) -> None:
        for k in self.kit:
            w, h = int(round(k["size_m"][0] * scale)), int(round(k["size_m"][1] * scale))
            img = np.clip(C.resize(k["img"], w, h), 0.0, 1.0)
            for copy in k["meta"].get("copiesAt", [k["frame_m"][0]]):
                _over(out, img, int(round((copy - camera_m) * scale)), int(round((walk_m + k["frame_m"][1]) * scale)))

    def previews(self, camera_stops=(0.0, 30.0, 60.0), walk_m: float | None = None):
        """`layers/NN_<layer>.jpg` (each layer alone, on the canvas colour), `layer_set.jpg`
        (the set composed) and `layer_set_travel.jpg` (the same screen after the camera has
        travelled — the layers slide apart). An area writes under `layers/<area>/`; with
        `walk_m` the composed views include the kit pieces."""
        folder = DOCS / self.realm_dir / "layers"
        if self.area:
            folder = folder / self.area
        folder.mkdir(parents=True, exist_ok=True)
        for old in folder.glob("[0-9][0-9]_*.jpg"):
            old.unlink()
        written = []
        for i, l in enumerate(self.layers):
            name = "%02d_%s.jpg" % (i + 1, l["name"].lower().replace(" ", "_").replace("'", ""))
            _save_jpg(self.compose(only={l["name"]}), folder / name)
            written.append(name)
        _save_jpg(self.compose(walk_m=walk_m), folder / "layer_set.jpg")
        frames = [self.compose(camera_m=c, scale=16, walk_m=walk_m) for c in camera_stops]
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
