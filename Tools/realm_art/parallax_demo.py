#!/usr/bin/env python3
"""A layer set as a page the owner can try anywhere: the game's view (36 x 20.25 m), every
separated piece on its own parallax layer, a camera to drag, a fighter for scale and the
concept to compare with — the same pieces the map will use, before any map exists.

    write_demo(bd, walk_m, out_dir, ...)       # bd: a backdrop.Backdrop with its pieces built

It writes `index.html` and one image per piece into `out_dir`, at 32 px per metre — the
density the game's design view shows (1152 x 648 for one screen), light enough for a phone.
Opaque plates go as JPEG, cut-outs as WebP with alpha. Publish the folder as an Artifact (the
page plus its images as supporting files). Nothing here knows a realm: `vk_castle.py --demo`
is the worked example.
"""

from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from PIL import Image

import common as C

DEMO_PX = 32                    # px per metre: the game's design view


def _save(img: np.ndarray, path_stem: Path) -> str:
    """A piece at DEMO_PX, as JPEG when it is opaque everywhere, else WebP with alpha."""
    pil = C.to_pil(img)
    opaque = float(img[..., 3].min()) > 0.995
    if opaque:
        path = path_stem.with_suffix(".jpg")
        pil.convert("RGB").save(path, "JPEG", quality=84, optimize=True, progressive=True)
    else:
        path = path_stem.with_suffix(".webp")
        pil.save(path, "WEBP", quality=82, method=6)
    return path.name


def _at(img: np.ndarray, size_m) -> np.ndarray:
    w, h = int(round(size_m[0] * DEMO_PX)), int(round(size_m[1] * DEMO_PX))
    return np.clip(C.resize(img, w, h), 0.0, 1.0)


def write_demo(bd, walk_m: float, out_dir: Path, title: str, subtitle: str, concept: Path, concept_top_m: float,
               concept_h_m: float, fighter: dict, walk_cap: dict | None = None, kit_order=None,
               camera=(0.0, 16.0), notes_html: str = "", water: dict | None = None, sway_tiles=(),
               ripple_tiles=()) -> dict:
    """Write the page. `fighter` = {"image": RGBA array, "size_m": (w, h), "centre_above_walk_m": 1.0};
    `walk_cap` = {"image", "size_m", "copies"} for the ground's light top (the ground atlas is
    not a piece of the set); `kit_order` lists kit tiles back to front (front kit pieces — an
    arcade — after the fighter); `camera` is how far the camera may travel east of the start
    (metres, min and max).

    `water` makes the water live (the page animates it): {"sea_top_m": the horizon, "sway_m": how far
    the sea's strokes sway at the waterline, "waterline_m": where near water meets the structure
    (None: no reflection), "tint", "tint_alpha", "reflect", "squash", "wobble_m", "foam": [{"image",
    "size_m", "y_m", "copies", "phase"}]}. Pieces whose tile is in `sway_tiles` are the sea that
    sways. The reflection mirrors whatever the screen shows above the waterline — the structure,
    the fighters — wobbled in thin bands, tinted and fading with depth: the same maths as the
    game's effect will use."""
    out_dir = Path(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    for old in out_dir.glob("p_*.*"):
        old.unlink()
    layers = []
    horizon = bd.horizon_m
    for i, l in enumerate(bd.layers):
        pieces = []
        for p in (q for q in bd.pieces if q["layer"] == l["name"]):
            name = _save(_at(p["img"], p["size_m"]), out_dir / f"p_{p['file']}")
            entry = dict(src=name, x=p["at_m"][0], y=p["at_m"][1] + horizon, w=p["size_m"][0], h=p["size_m"][1])
            if p["tile"] in sway_tiles:
                entry["sway"] = True
            if p["tile"] in ripple_tiles:
                entry["ripple"] = True
            pieces.append(entry)
        holds = ", ".join(p["name"] for p in bd.pieces if p["layer"] == l["name"])
        layers.append(dict(name=l["name"], parallax=l["px"], front=l["front"], pieces=pieces, kind="far", holds=holds))
    kit = {k["tile"]: k for k in bd.kit}
    order = kit_order or [k["tile"] for k in bd.kit]
    back, front = [], []
    for tile in order:
        k = kit[tile]
        name = _save(_at(k["img"], k["size_m"]), out_dir / f"p_{k['file']}")
        copies = k["meta"].get("copiesAt", [k["frame_m"][0]])
        entry = dict(name=k["meta"].get("layer", "Near"), holds=k["name"], parallax=1.0, kind="kit",
                     pieces=[dict(src=name, x=c, y=walk_m + k["frame_m"][1], w=k["size_m"][0], h=k["size_m"][1]) for c in copies])
        (front if k["meta"].get("front") else back).append(entry)
    if walk_cap is not None:
        name = _save(_at(walk_cap["image"], walk_cap["size_m"]), out_dir / "p_walk_cap")
        back.append(dict(name="Battlefield", holds="the walk's light top (the ground the fighters stand on)", parallax=1.0, kind="ground",
                         pieces=[dict(src=name, x=c, y=walk_m, w=walk_cap["size_m"][0], h=walk_cap["size_m"][1])
                                 for c in walk_cap["copies"]]))
    fimg = _at(fighter["image"], fighter["size_m"])
    fname = _save(fimg, out_dir / "p_fighter")
    cname = "concept.jpg"
    Image.open(concept).convert("RGB").resize((1152, round(1152 * concept_h_m / 36.0)), Image.LANCZOS).save(
        out_dir / cname, "JPEG", quality=84, optimize=True, progressive=True)

    live = None
    if water is not None:
        foam = []
        for i, fm in enumerate(water.get("foam", [])):
            name = _save(_at(fm["image"], fm["size_m"]), out_dir / f"p_foam_{i + 1}")
            foam.append(dict(src=name, y=fm["y_m"], w=fm["size_m"][0], h=fm["size_m"][1], copies=fm["copies"],
                             phase=fm.get("phase", i * 1.7)))
        live = dict(seaTop=water["sea_top_m"], sway=water.get("sway_m", 0.12), waterline=water.get("waterline_m"),
                    tint=water.get("tint", "#2f6f86"), tintAlpha=water.get("tint_alpha", 0.35),
                    reflect=water.get("reflect", 0.5), squash=water.get("squash", 0.85),
                    wobble=water.get("wobble_m", 0.14), fade=water.get("fade", 1.4), foam=foam)
    far_back = [l for l in layers if not l["front"]]
    far_front = [l for l in layers if l["front"]]
    scene = dict(view=[36.0, 20.25], walk=walk_m, horizon=horizon, canvas=bd.canvas_hex, camera=list(camera),
                 stack=far_back + back + [dict(name="Fighter", holds="Pomegraknight, 2 m tall, for scale", parallax=1.0, kind="fighter",
                                                pieces=[dict(src=fname, x=18.0 - fighter["size_m"][0] / 2,
                                                             y=walk_m - fighter["centre_above_walk_m"] - fighter["size_m"][1] / 2,
                                                             w=fighter["size_m"][0], h=fighter["size_m"][1])])]
                 + front + far_front,
                 concept=dict(src=cname, top=concept_top_m, h=concept_h_m), water=live)
    html = PAGE.replace("__TITLE__", title).replace("__SUBTITLE__", subtitle).replace("__NOTES__", notes_html)
    html = html.replace("__SCENE__", json.dumps(scene, separators=(",", ":")))
    (out_dir / "index.html").write_text(html, encoding="utf-8")
    sizes = {f.name: f.stat().st_size for f in out_dir.iterdir() if f.is_file()}
    return dict(files=sorted(sizes), bytes=sum(sizes.values()))


PAGE = r"""<title>__TITLE__</title>
<meta name="claude:viewport-fit-sides" content="cover">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Fraunces:opsz,wght@9..144,560&family=Inter:wght@400;500;600&display=swap">
<style>
/* Layout: one column; the game's view on top, its controls under it, then the concept and the layer list. */
:root {
  --bg: #f6efe9; --panel: #fffaf5; --fg: #2a2430; --muted: #6f6470; --line: #e2d5cc;
  --accent: #c4553f; --accent-fg: #ffffff; --chip: #efe3da;
  --display: "Fraunces", Georgia, "Times New Roman", serif;
  --text: "Inter", system-ui, -apple-system, "Segoe UI", sans-serif;
}
@media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) {
  --bg: #1b1820; --panel: #241f2a; --fg: #f1e9e4; --muted: #b3a6ad; --line: #3a3240;
  --accent: #e98a72; --accent-fg: #1b1820; --chip: #302838; color-scheme: dark } }
:root[data-theme="dark"] {
  --bg: #1b1820; --panel: #241f2a; --fg: #f1e9e4; --muted: #b3a6ad; --line: #3a3240;
  --accent: #e98a72; --accent-fg: #1b1820; --chip: #302838; color-scheme: dark }
body { background: var(--bg); color: var(--fg); font-family: var(--text); line-height: 1.5; }
.wrap { max-width: 1180px; margin: 0 auto; padding-block: 18px 40px;
  padding-left: max(16px, env(safe-area-inset-left, 0px)); padding-right: max(16px, env(safe-area-inset-right, 0px));
  display: grid; gap: 18px; }
h1 { font-family: var(--display); font-weight: 560; font-size: clamp(1.5rem, 4vw, 2.2rem); margin: 0; text-wrap: balance; }
h2 { font-family: var(--display); font-weight: 560; font-size: 1.2rem; margin: 0 0 8px; }
.sub { color: var(--muted); margin: 4px 0 0; max-width: 70ch; }
.stage { position: relative; width: 100%; aspect-ratio: 16 / 9; max-width: 100%; border-radius: 6px; overflow: hidden;
  touch-action: pan-y; cursor: grab; background: var(--chip); }
.stage.drag { cursor: grabbing; }
.stage canvas { width: 100%; height: 100%; display: block; }
.readout { position: absolute; left: 10px; top: 8px; padding: 2px 8px; border-radius: 4px; font-size: 12px;
  background: rgba(20, 16, 24, .55); color: #fff; font-variant-numeric: tabular-nums; pointer-events: none; }
.controls { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
button { font: 500 14px var(--text); border: 1px solid var(--line); background: var(--panel); color: var(--fg);
  border-radius: 6px; padding: 8px 14px; min-height: 40px; cursor: pointer; touch-action: none; }
button.primary { background: var(--accent); color: var(--accent-fg); border-color: transparent; }
button[aria-pressed="true"] { background: var(--fg); color: var(--bg); }
button:focus-visible, input:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
.range { display: flex; align-items: center; gap: 8px; flex: 1 1 220px; min-width: 0; }
.range input { flex: 1; min-width: 0; accent-color: var(--accent); }
.range label { color: var(--muted); font-size: 13px; white-space: nowrap; }
.grid { display: grid; grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); gap: 18px; align-items: start; }
@media (max-width: 760px) { .grid { grid-template-columns: minmax(0, 1fr); } }
.card { background: var(--panel); border: 1px solid var(--line); border-radius: 8px; padding: 14px 16px; min-width: 0; }
.concept img { width: 100%; border-radius: 4px; display: block; }
.cap { color: var(--muted); font-size: 13px; margin: 8px 0 0; }
.layers { display: grid; gap: 2px; margin: 0; padding: 0; list-style: none; }
.layers li { display: grid; grid-template-columns: auto 1fr auto; gap: 10px; align-items: center; padding: 5px 0;
  border-bottom: 1px solid var(--line); font-size: 14px; }
.layers li:last-child { border-bottom: 0; }
.px { font-variant-numeric: tabular-nums; color: var(--muted); font-size: 13px; white-space: nowrap; }
.ln { font-weight: 600; margin-right: 6px; }
.holds { color: var(--muted); font-size: 13px; }
.notes { max-width: 72ch; }
.notes p { margin: 0 0 10px; }
@media (prefers-reduced-motion: reduce) { * { scroll-behavior: auto !important; } }
</style>
<div class="wrap">
  <header>
    <h1>__TITLE__</h1>
    <p class="sub">__SUBTITLE__</p>
  </header>
  <div class="stage" id="stage" aria-label="The game's view: drag sideways to move the camera">
    <canvas id="view"></canvas>
    <div class="readout" id="readout">camera +0.0 m</div>
  </div>
  <div class="controls">
    <button id="left" aria-label="Move the camera west">&#9664; West</button>
    <button id="right" aria-label="Move the camera east">East &#9654;</button>
    <div class="range"><label for="cam">Camera</label><input id="cam" type="range" step="0.1"></div>
    <button id="home" class="primary">Opening screen</button>
    <button id="compare" aria-pressed="false">Compare with the concept</button>
    <button id="waves" aria-pressed="true" hidden>Water moves</button>
  </div>
  <div class="range" id="wipeRow" hidden><label for="wipe">Concept &#8596; game</label><input id="wipe" type="range" min="0" max="100" value="50"></div>
  <div class="grid">
    <section class="card concept">
      <h2>The approved concept</h2>
      <img id="conceptImg" alt="The approved concept picture of Vanilla Castle's sea wall">
      <p class="cap">One painting. The view above is built from pieces cut out of it and repainted where something hid them.</p>
    </section>
    <section class="card">
      <h2>The standard layers, far to near</h2>
      <ul class="layers" id="layers"></ul>
      <p class="cap">Every scene uses the same layer names: Sky, Far, Middle behind the fight; Near, Battlefield, Front at the fight; Foreground before it. Parallax is how far a layer moves for each metre the camera moves: 1 moves with the ground, under 1 is farther, over 1 is nearer.</p>
    </section>
  </div>
  <section class="card notes">__NOTES__</section>
</div>
<script>
const S = __SCENE__;
const stage = document.getElementById('stage'), cv = document.getElementById('view'), ctx = cv.getContext('2d');
const readout = document.getElementById('readout'), cam = document.getElementById('cam');
const wipe = document.getElementById('wipe'), wipeRow = document.getElementById('wipeRow');
const compareBtn = document.getElementById('compare');
cam.min = S.camera[0]; cam.max = S.camera[1]; cam.value = 0;
let camera = 0, facing = 1, comparing = false;
const hidden = new Set();
const images = new Map();
function load(src) {
  if (!images.has(src)) { const im = new Image(); im.onload = draw; im.src = src; images.set(src, im); }
  return images.get(src);
}
S.stack.forEach(l => l.pieces.forEach(p => load(p.src)));
const concept = load(S.concept.src);
document.getElementById('conceptImg').src = S.concept.src;

function size() {
  const r = stage.getBoundingClientRect(), d = Math.min(window.devicePixelRatio || 1, 2);
  cv.width = Math.round(r.width * d); cv.height = Math.round(r.height * d); draw();
}
let clock = 0;
let moving = !!S.water && !matchMedia('(prefers-reduced-motion: reduce)').matches;
const snap = document.createElement('canvas'), sctx = snap.getContext('2d');
function drawSwayed(im, p, x, k) {
  // the sea: the plate as painted, and over it two copies of its water drifting a little apart and
  // back, fading in and out by turns — the strokes stay whole and seem to move and glint; the
  // drift is larger toward the viewer (three zones, each a soft overlap of the next)
  const w8 = S.water, iw = im.naturalWidth, ih = im.naturalHeight, t = clock;
  const y0 = p.y * k, h = p.h * k;
  ctx.drawImage(im, x, y0, p.w * k, h);
  const seaY = Math.max(y0, w8.seaTop * k), bottom = y0 + h;
  const zones = [[0.0, 0.25, 0.25], [0.2, 0.6, 0.6], [0.55, 1.0, 1.0]];
  const span = bottom - seaY;
  for (const [a, b, gain] of zones) {
    const top = seaY + a * span, hgt = (b - a) * span;
    const sy = (top - y0) / h * ih, sh = hgt / h * ih;
    const drift = w8.sway * k * gain;
    for (const [phase, dir] of [[0, 1], [Math.PI, -1]]) {
      ctx.globalAlpha = 0.22 + 0.18 * Math.sin(t * 0.8 + phase + a * 3);
      ctx.drawImage(im, 0, sy, iw, sh, x + dir * drift * Math.sin(t * 0.33 + phase + a * 2), top, p.w * k, hgt);
    }
  }
  ctx.globalAlpha = 1;
}
function drawRippled(im, p, x, k) {
  // a reflection breaks into thin streaks that shift a little, smoothly from row to row
  const ih = im.naturalHeight, iw = im.naturalWidth, t = clock, y0 = p.y * k, h = p.h * k, band = 2;
  const amp = (S.water ? S.water.wobble : 0.1) * k * 0.6;
  for (let dy = 0; dy < h; dy += band) {
    const off = Math.sin(t * 1.3 + (y0 + dy) * 0.12) * amp * (0.3 + dy / h);
    ctx.drawImage(im, 0, dy / h * ih, iw, band / h * ih, x + off, y0 + dy, p.w * k, band);
  }
}
function applyWater(W, H, k) {
  const w8 = S.water, t = clock;
  if (w8.waterline != null) {
    // the reflection: what the screen shows just above the waterline, mirrored, wobbled, tinted
    const wl = Math.round(w8.waterline * k), depth = H - wl;
    if (depth > 0) {
      const srcH = Math.min(wl, Math.ceil(depth / w8.squash) + 4);
      snap.width = W; snap.height = srcH;
      sctx.globalCompositeOperation = 'source-over'; sctx.globalAlpha = 1;
      sctx.drawImage(cv, 0, wl - srcH, W, srcH, 0, 0, W, srcH);
      sctx.globalCompositeOperation = 'source-atop'; sctx.globalAlpha = w8.tintAlpha;
      sctx.fillStyle = w8.tint; sctx.fillRect(0, 0, W, srcH);
      const band = 2;
      for (let d = 0; d < depth; d += band) {
        const f = d / depth, s = srcH - (d + band) / w8.squash;
        if (s < 0) break;
        const off = Math.sin(t * 1.3 + d / (0.6 * k) * 6.283) * w8.wobble * k * (0.25 + 0.75 * f);
        ctx.globalAlpha = w8.reflect * Math.pow(1 - f, w8.fade);
        ctx.drawImage(snap, 0, s, W, band / w8.squash, off, wl + d, W, band);
      }
      ctx.globalAlpha = 1;
    }
  }
  for (const fm of w8.foam) {
    const im = images.get(fm.src); if (!im || !im.complete || !im.naturalWidth) continue;
    for (const c of fm.copies) {
      const ph = fm.phase + c * 0.37;
      const x = (c - camera + Math.sin(t * 0.6 + ph) * 0.12) * k;
      if (x > W || x + fm.w * k < 0) continue;
      ctx.globalAlpha = 0.7 + 0.3 * Math.sin(t * 0.9 + ph);
      ctx.drawImage(im, x, fm.y * k, fm.w * k, fm.h * k);
    }
  }
  ctx.globalAlpha = 1;
}
function draw() {
  const W = cv.width, H = cv.height, k = W / S.view[0];
  ctx.fillStyle = S.canvas; ctx.fillRect(0, 0, W, H);
  ctx.imageSmoothingQuality = 'high';
  const water = S.water && !hidden.has('water');
  let watered = false;
  for (const [li, l] of S.stack.entries()) {
    if (water && !watered && l.kind === 'far' && l.front) { applyWater(W, H, k); watered = true; }
    if (hidden.has(li)) continue;
    for (const p of l.pieces) {
      const im = images.get(p.src); if (!im || !im.complete || !im.naturalWidth) continue;
      if (l.kind === 'fighter') {
        const x = (p.x) * k, y = p.y * k;
        ctx.save();
        if (facing < 0) { ctx.translate(x + p.w * k, y); ctx.scale(-1, 1); ctx.drawImage(im, 0, 0, p.w * k, p.h * k); }
        else ctx.drawImage(im, x, y, p.w * k, p.h * k);
        ctx.restore();
        continue;
      }
      const x = (p.x - camera * l.parallax) * k;
      if (x > W || x + p.w * k < 0) continue;
      if (p.sway && water) { drawSwayed(im, p, x, k); continue; }
      if (p.ripple && water) { drawRippled(im, p, x, k); continue; }
      ctx.drawImage(im, x, p.y * k, p.w * k, p.h * k);
    }
  }
  if (water && !watered) applyWater(W, H, k);
  if (comparing && concept.complete && concept.naturalWidth) {
    const split = W * wipe.value / 100;
    ctx.save(); ctx.beginPath(); ctx.rect(0, 0, split, H); ctx.clip();
    ctx.drawImage(concept, 0, S.concept.top * k, W, S.concept.h * k);
    ctx.restore();
    ctx.fillStyle = '#ffffff'; ctx.fillRect(split - 1, 0, 2, H);
  }
  readout.textContent = comparing ? 'concept (left) | game, opening screen (right)'
    : 'camera ' + (camera >= 0 ? '+' : '') + camera.toFixed(1) + ' m';
}
function setCamera(v) {
  const c = Math.max(S.camera[0], Math.min(S.camera[1], v));
  if (c !== camera) facing = c > camera ? 1 : -1;
  camera = c; cam.value = c;
  if (comparing && camera !== 0) { comparing = false; compareBtn.setAttribute('aria-pressed', 'false'); wipeRow.hidden = true; }
  draw();
}
cam.addEventListener('input', () => setCamera(parseFloat(cam.value)));
document.getElementById('home').addEventListener('click', () => setCamera(0));
compareBtn.addEventListener('click', () => {
  comparing = !comparing; compareBtn.setAttribute('aria-pressed', String(comparing)); wipeRow.hidden = !comparing;
  if (comparing) camera = 0, cam.value = 0;
  draw();
});
wipe.addEventListener('input', draw);
function hold(btn, dir) {
  let timer = null;
  const step = () => setCamera(camera + dir * 0.25);
  const start = e => { e.preventDefault(); step(); timer = setInterval(step, 30); };
  const stop = () => { clearInterval(timer); timer = null; };
  btn.addEventListener('pointerdown', start);
  ['pointerup', 'pointerleave', 'pointercancel'].forEach(t => btn.addEventListener(t, stop));
  btn.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); step(); } });
}
hold(document.getElementById('left'), -1);
hold(document.getElementById('right'), 1);
let dragX = null, dragCam = 0;
stage.addEventListener('pointerdown', e => { dragX = e.clientX; dragCam = camera; stage.classList.add('drag'); stage.setPointerCapture(e.pointerId); });
stage.addEventListener('pointermove', e => {
  if (dragX === null) return;
  const metresPerPx = S.view[0] / stage.getBoundingClientRect().width;
  setCamera(dragCam - (e.clientX - dragX) * metresPerPx);
});
['pointerup', 'pointercancel'].forEach(t => stage.addEventListener(t, () => { dragX = null; stage.classList.remove('drag'); }));
window.addEventListener('keydown', e => {
  if (e.target.tagName === 'INPUT') return;
  if (e.key === 'ArrowLeft') setCamera(camera - 0.5);
  if (e.key === 'ArrowRight') setCamera(camera + 0.5);
});
const list = document.getElementById('layers');
S.stack.forEach((l, i) => {
  const li = document.createElement('li');
  const id = 'layer' + i;
  li.innerHTML = '<input type="checkbox" checked id="' + id + '"><label for="' + id + '"><span class="ln"></span><span class="holds"></span></label><span class="px"></span>';
  li.querySelector('.ln').textContent = l.name;
  li.querySelector('.holds').textContent = l.holds || '';
  li.querySelector('.px').textContent = l.kind === 'fighter' ? 'stands on the walk' : 'parallax ' + l.parallax;
  li.querySelector('input').addEventListener('change', ev => { ev.target.checked ? hidden.delete(i) : hidden.add(i); draw(); });
  list.appendChild(li);
});
if (S.water) {
  (S.water.foam || []).forEach(f => load(f.src));
  const waves = document.getElementById('waves');
  waves.hidden = false;
  waves.setAttribute('aria-pressed', String(moving));
  const loop = ts => { clock = ts / 1000; draw(); if (moving) requestAnimationFrame(loop); };
  waves.addEventListener('click', () => {
    moving = !moving; waves.setAttribute('aria-pressed', String(moving));
    if (moving) requestAnimationFrame(loop); else draw();
  });
  if (moving) requestAnimationFrame(loop);
  const li = document.createElement('li');
  li.innerHTML = '<input type="checkbox" checked id="layerWater"><label for="layerWater"><span class="ln">Water</span><span class="holds"></span></label><span class="px">effect</span>';
  li.querySelector('.holds').textContent = S.water.waterline != null
    ? 'the sea moves, everything standing in it is reflected, foam along the waterline (code, no painting)'
    : 'the sea moves (code, no painting)';
  li.querySelector('input').addEventListener('change', ev => { ev.target.checked ? hidden.delete('water') : hidden.add('water'); draw(); });
  list.appendChild(li);
}
new ResizeObserver(size).observe(stage);
size();
</script>
"""
