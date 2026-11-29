#!/usr/bin/env python3
"""Save the main-page concept pictures generated in Tripo Studio (web).

Reads the harvest (Tools/mainpage/harvest.js, run in the signed-in page; its result lands in
the session transcript) and, for every picture in it, writes:

  <originals>/MainPage/<ID>.png     full size, outside git (default /Users/cyclops/fableland/ArtOriginals)
  Docs/Art/MainPage/<ID>.jpg        preview, 1600 px wide, tracked
  Docs/Art/MainPage/manifest.json   id -> files, size, time, Tripo source, input, prompt as typed

The prompt is rebuilt from Docs/Art/MainPage/prompts.json (blocks + sheets), as typed in the page.
Usage: fetch_mainpage.py <session-transcript.jsonl | harvest.json> [--only-missing] [--originals DIR]
Shares find_harvest / signed_url with Tools/style_exploration/fetch_tripo_images.py.
"""
import json, os, sys, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Tools", "style_exploration"))
from fetch_tripo_images import find_harvest, signed_url  # noqa: E402

DOCS = os.path.join(ROOT, "Docs", "Art", "MainPage")
RECIPE = os.path.join(DOCS, "prompts.json")


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    only_missing = "--only-missing" in sys.argv
    base = sys.argv[sys.argv.index("--originals") + 1] if "--originals" in sys.argv else "/Users/cyclops/fableland/ArtOriginals"
    orig_dir = os.path.join(base, "MainPage")
    os.makedirs(orig_dir, exist_ok=True)
    recipe = json.load(open(RECIPE, encoding="utf-8"))
    harvest = find_harvest(sys.argv[1])
    man_path = os.path.join(DOCS, "manifest.json")
    manifest = json.load(open(man_path, encoding="utf-8")) if os.path.exists(man_path) else {"images": []}
    known = {m["id"]: m for m in manifest["images"]}

    from PIL import Image

    errors, saved = [], 0
    for e in harvest["e"]:
        sid = e["id"]
        if e.get("failed") or not e["i"]:
            print("%-8s nothing to fetch (%d matching entries)" % (sid, e.get("hits", 0)))
            continue
        base_id = sid.split("~")[0]                      # a re-roll "MP-A~2" shares MP-A's recipe
        sheet = recipe["sheets"][base_id]
        prompt = sheet["prompt"].format(**recipe["blocks"])
        url, epoch, src = signed_url(harvest["kp"], e["i"][0])
        stem = sid.replace("~", "-r")
        original = os.path.join(orig_dir, stem + ".png")
        preview = os.path.join(DOCS, stem + ".jpg")
        if only_missing and os.path.exists(original) and os.path.exists(preview):
            continue
        if epoch < time.time():
            errors.append("%s: link expired" % sid)
            continue
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
            with urllib.request.urlopen(req, timeout=120) as resp:
                data = resp.read()
        except Exception as ex:
            errors.append("%s: %s" % (sid, ex))
            continue
        with open(original, "wb") as f:
            f.write(data)
        im = Image.open(original).convert("RGB")
        w, h = im.size
        small = im.resize((1600, round(h * 1600 / w)), Image.LANCZOS) if w > 1600 else im
        small.save(preview, "JPEG", quality=86, optimize=True, progressive=True)
        known[sid] = {"id": sid, "file": stem + ".jpg", "original": original, "size": [w, h], "bytes": len(data),
                      "generated": (e.get("d") or "") + " " + e.get("t", ""), "model": "GPT Image 2.5",
                      "source": "Tripo Studio web / generate-image/" + src, "input": sheet["input"],
                      "what": sheet["what"], "prompt": prompt}
        saved += 1
        print("saved %-8s %dx%d %.1f MB -> %s" % (sid, w, h, len(data) / 1e6, preview))
    manifest["images"] = sorted(known.values(), key=lambda m: m["id"])
    manifest["note"] = "Main-page concept art. Originals live outside git, in ArtOriginals/MainPage/."
    json.dump(manifest, open(man_path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("saved %d; manifest has %d" % (saved, len(manifest["images"])))
    if errors:
        print("ERRORS:\n  " + "\n  ".join(errors))
        sys.exit(1)


if __name__ == "__main__":
    main()
