#!/usr/bin/env python3
"""Save the concept images generated in Tripo Studio (web) next to their prompts.

Tripo Studio has no export for a batch of generations, and its image links are signed
per file. The harvest step (run in the owner's signed-in browser pane) lists, for every
generation, the scene it was asked for, the model, and each image's path + expiry +
signature. This script rebuilds the signed links from that listing, downloads the files,
matches each to its entry in prompts.json, and writes:

  <originals>/<ID>[-mjN].png                            full size, not in git (Tools/art_originals.py
                                                        says where: a durable folder if one is set
                                                        up, else Docs/Art/StyleExploration/_originals/)
  Docs/Art/StyleExploration/img/<ID>[-mjN].jpg          preview, tracked
  Docs/Art/StyleExploration/manifest.json               id -> files, model, prompt, source

Usage:
  fetch_tripo_images.py <harvest.json | session-transcript.jsonl> [--only-missing]
                        [--realm VK | --set kit] [--recipe recipe.json ...]

--realm CODE files the images in that realm's art home (Docs/Art/Realms/<Realm>/, see
Tools/style_exploration/realm_homes.py): the preview under the sheet's `kind` — concept,
components or layers, read from the recipe — and a row in the home's manifest.json that also
carries what the sheet is, its input image, its cost and whether it was kept. The realm's
README is rewritten at the end. This is where everything made since the picks goes.

--set NAME writes previews and the manifest under StyleExploration/NAME/ instead (the
overworld kit sheets use "kit", the Vanilla Kingdom's pilot "vkb", so they stay out of the
concept gallery). A harvest entry that carries its own "id" and prompt "p" needs no entry in
prompts.json; if its "p" is "@recipe…", the prompt is read from a --recipe file by that id
(Tools/realm_art/vkb_prompts.json, Tools/realm_art/vk_lookc_prompts.json,
Tools/foe_art/foe_prompts.json).

  fetch_tripo_images.py --want ID [ID ...] --recipe recipe.json [...]
prints the harvest script (tripo_harvest.js) with its WANT list filled in for those sheets —
each id with the first words of its prompt as typed — ready to run in the page.

Without --realm or --set the images are exploration concepts (prompts.json): they land in
StyleExploration/img/; run realm_homes.py --move to file them in their realm's home.

A session transcript is accepted because that is where the harvest lands when it is read
out of the page: the last "TRIPO_HARVEST_V1{...}" block in the file is used.
Needs Pillow (use /usr/bin/python3 or /opt/homebrew/bin/python3 on the dev Mac).
"""
import base64, json, os, sys, time, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "Docs", "Art", "StyleExploration")
BASE = "https://tripo-data.rg1.data.tripo3d.com/generate-image/"
MARK = "TRIPO_HARVEST_V1"
MODEL_NAMES = {"G": "GPT Image 2.5", "M": "Midjourney v8.2"}

sys.path.insert(0, os.path.join(ROOT, "Tools"))
sys.path.insert(0, HERE)
import art_originals  # noqa: E402


def find_harvest(path):
    """Return the harvest dict from a plain JSON file or from the last marker in a JSONL."""
    raw = open(path, encoding="utf-8").read()
    if MARK not in raw:
        return json.loads(raw)
    found = []

    def walk(node):
        if isinstance(node, str):
            if MARK in node:
                found.append(node)
        elif isinstance(node, dict):
            for v in node.values():
                walk(v)
        elif isinstance(node, list):
            for v in node:
                walk(v)

    for line in raw.splitlines():
        if MARK not in line:
            continue
        try:
            walk(json.loads(line))
        except Exception:
            continue
    best = None
    for text in found:
        # the tool result may be a JSON-quoted string: unquote until the marker leads
        for _ in range(3):
            stripped = text.strip()
            if stripped.startswith(MARK):
                break
            if stripped.startswith('"'):
                try:
                    # raw_decode: the quoted result is followed by the tool's own footer text
                    text, _ = json.JSONDecoder().raw_decode(stripped)
                    continue
                except Exception:
                    pass
            cut = text.find(MARK)
            if cut > 0 and text[cut - 1] == '"':
                # a quoted result inside a batch's text ("[tool] \"TRIPO…\""): decode that string
                try:
                    text, _ = json.JSONDecoder().raw_decode(text[cut - 1:])
                    continue
                except Exception:
                    pass
            text = text[cut:]
        body = text.strip()[len(MARK):]
        try:
            data, _ = json.JSONDecoder().raw_decode(body)
        except Exception:
            continue
        if isinstance(data, dict) and "e" in data:
            best = data  # keep the last valid one
    if best is None:
        raise SystemExit("no readable %s block in %s" % (MARK, path))
    return best


def preview_rgb(path):
    """An original as RGB for its preview. GPT Image 2.5 sometimes returns a TRANSPARENT sheet
    (RGBA, alpha 0 behind the pieces); dropping the alpha shows the colour left in the clear
    pixels — black with a glowing halo — and such sheets were taken for failures. A transparent
    original is shown on a light checkerboard instead, so its preview says what it is."""
    from PIL import Image
    im = Image.open(path)
    if im.mode in ("RGBA", "LA", "PA") or (im.mode == "P" and "transparency" in im.info):
        im = im.convert("RGBA")
        lo, hi = im.getchannel("A").getextrema()
        if lo < 128:
            w, h = im.size
            board = Image.new("RGB", (w, h), (226, 226, 226))
            cell = max(8, w // 64)
            dark = Image.new("RGB", (cell, cell), (200, 200, 200))
            for y in range(0, h, cell):
                for x in range((y // cell) % 2 * cell, w, 2 * cell):
                    board.paste(dark, (x, y))
            board.paste(im, (0, 0), im)
            return board
    return im.convert("RGB")


def signed_url(kp, record):
    path, epoch, signature = record.split("|")
    resource = BASE + path
    policy = json.dumps({"Statement": [{"Resource": resource, "Condition": {"DateLessThan": {"AWS:EpochTime": int(epoch)}}}]},
                        separators=(",", ":"))
    b64 = base64.b64encode(policy.encode()).decode().replace("+", "-").replace("=", "_").replace("/", "~")
    return "%s?Key-Pair-Id=%s&Policy=%s&Signature=%s" % (resource, kp, b64, signature), int(epoch), path


def recipe_sheets(paths):
    """id -> sheet, from recipe files ({"blocks": {...}, "sheets": {id: {"prompt": "...{block}...", ...}}}),
    with "prompt" expanded to the text as typed. A harvest entry whose "p" starts with
    "@recipe" takes its prompt from here, so the long text does not have to travel back out of
    the page. A sheet may also say what it is for the realm's ledger: "kind" (concept,
    components, layers), "what", "input" (the id of the image it was given), "credits", "kept"."""
    found = {}
    for path in paths:
        data = json.load(open(path, encoding="utf-8"))
        for sheet_id, sheet in data.get("sheets", {}).items():
            found[sheet_id] = dict(sheet, prompt=sheet["prompt"].format(**data.get("blocks", {})))
    return found


def want_script(ids, sheets):
    """tripo_harvest.js with WANT = [[id, the first words of that sheet's prompt], ...]."""
    js = open(os.path.join(HERE, "tripo_harvest.js"), encoding="utf-8").read()
    start, end = js.index("const WANT = ["), js.index("];", js.index("const WANT = [")) + 2
    rows = []
    for sheet_id in ids:
        if sheet_id not in sheets:
            raise SystemExit("%s is in no --recipe file" % sheet_id)
        rows.append("    [%s, %s]," % (json.dumps(sheet_id), json.dumps(sheets[sheet_id]["prompt"][:60], ensure_ascii=False)))
    return js[:start] + "const WANT = [\n" + "\n".join(rows) + "\n  ];" + js[end:]


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    if sys.argv[1] == "--want":
        files = [sys.argv[i + 1] for i, a in enumerate(sys.argv) if a == "--recipe"]
        ids = [a for i, a in enumerate(sys.argv[2:], 2) if not a.startswith("--") and sys.argv[i - 1] != "--recipe"]
        print(want_script(ids, recipe_sheets(files)))
        return
    only_missing = "--only-missing" in sys.argv
    out_set = sys.argv[sys.argv.index("--set") + 1] if "--set" in sys.argv else ""
    realm = sys.argv[sys.argv.index("--realm") + 1] if "--realm" in sys.argv else ""
    sheets = recipe_sheets([sys.argv[i + 1] for i, a in enumerate(sys.argv) if a == "--recipe"])
    harvest = find_harvest(sys.argv[1])
    for e in harvest["e"]:
        if e.get("id") and str(e.get("p", "")).startswith("@recipe"):
            if e["id"] not in sheets:
                raise SystemExit("%s: its prompt is in a recipe file — pass it with --recipe" % e["id"])
            e["p"] = sheets[e["id"]]["prompt"]
    prompts = json.load(open(os.path.join(OUT, "prompts.json"), encoding="utf-8"))
    entries = prompts["entries"]
    originals = str(art_originals.home())
    os.makedirs(originals, exist_ok=True)
    home = ""
    if realm:
        import realm_homes
        home = realm_homes.home_of(realm)
        if home is None:
            raise SystemExit("--realm %s: no such realm in Docs/Art/Realms/realms.json" % realm)
        img_dir = ""                      # per sheet: <home>/<kind>/
        manifest_path = os.path.join(ROOT, home, "manifest.json")
    else:
        img_dir = os.path.join(OUT, out_set, "img") if out_set else os.path.join(OUT, "img")
        os.makedirs(img_dir, exist_ok=True)
        manifest_path = os.path.join(OUT, out_set, "manifest.json") if out_set else os.path.join(OUT, "manifest.json")
    manifest = json.load(open(manifest_path, encoding="utf-8")) if os.path.exists(manifest_path) else {"images": []}
    known = {m["file"]: m for m in manifest["images"]}

    from PIL import Image

    failed_generations, saved, skipped, errors = [], 0, 0, []
    for e in harvest["e"]:
        if e.get("id"):
            # the harvest names the entry itself and carries the prompt as typed
            parts = e["id"].split("-")
            p = {"id": e["id"], "world": parts[1] if len(parts) > 2 else parts[0], "letter": parts[-1],
                 "prompt": e.get("p", ""), "scene": e.get("p", "")}
        else:
            matches = [p for p in entries if p["scene"].startswith(e["s"].rstrip())]
            if len(matches) != 1:
                errors.append("scene %r matches %d prompts" % (e["s"], len(matches)))
                continue
            p = matches[0]
        model = MODEL_NAMES.get(e["m"], e["m"])
        if e.get("failed") or not e["i"]:
            failed_generations.append("%s (%s, %s)" % (p["id"], model, e.get("t", "")))
            continue
        for n, record in enumerate(e["i"]):
            url, epoch, src_path = signed_url(harvest["kp"], record)
            stem = p["id"] if e["m"] == "G" else "%s-mj%d" % (p["id"], n + 1)
            original = os.path.join(originals, stem + ".png")
            sheet = sheets.get(p["id"], {})
            kind = sheet.get("kind", "components")
            if realm:
                img_dir = os.path.join(ROOT, home, kind)
                os.makedirs(img_dir, exist_ok=True)
            preview = os.path.join(img_dir, stem + ".jpg")
            if only_missing and art_originals.find(stem, quiet=True) and os.path.exists(preview):
                skipped += 1
                continue
            if epoch < time.time():
                errors.append("%s: link expired" % stem)
                continue
            try:
                req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
                with urllib.request.urlopen(req, timeout=120) as resp:
                    data = resp.read()
            except Exception as ex:
                errors.append("%s: %s" % (stem, ex))
                continue
            with open(original, "wb") as f:
                f.write(data)
            im = preview_rgb(original)
            w, h = im.size
            limit = 1600 if w >= h * 1.2 else 1100
            if max(w, h) > limit:
                scale = limit / float(max(w, h))
                im_small = im.resize((round(w * scale), round(h * scale)), Image.LANCZOS)
            else:
                im_small = im
            im_small.save(preview, "JPEG", quality=86, optimize=True, progressive=True)
            prompt_sent = p["prompt"]
            if e["m"] == "M":
                # what was typed for Midjourney: the same prompt without the "16:9 widescreen"
                # clause (its output is always square here) — except the first trial, which
                # kept it and added "--ar 16:9" (ignored by this integration).
                if e.get("w"):
                    prompt_sent = prompt_sent + (" --ar 16:9" if e.get("ar") else "")
                else:
                    prompt_sent = prompt_sent.replace(", 16:9 widescreen,", ",")
            known[stem + ".jpg"] = {
                "file": stem + ".jpg", "original": "_originals/" + stem + ".png", "id": p["id"], "world": p["world"],
                "letter": p["letter"], "model": model, "variant": n + 1 if e["m"] == "M" else 0,
                # the day comes from the harvest ("d"); the first batches (2026-11-25) carried none
                "size": [w, h], "bytes": len(data), "generated": (e.get("d") or "2026-11-25") + " " + e.get("t", ""),
                "source": "Tripo Studio web / generate-image/" + src_path, "prompt": prompt_sent,
            }
            if realm:
                known[stem + ".jpg"].update({
                    "kind": kind, "what": sheet.get("what", ""), "input": sheet.get("input", ""),
                    "credits": sheet.get("credits", 20 if e["m"] == "G" else 40), "kept": sheet.get("kept"),
                    "path": "/".join([home.replace(os.sep, "/"), kind, stem + ".jpg"]),
                    "original": stem + ".png",
                })
            saved += 1
            print("saved %-12s %4dx%-4d %5.1f MB  (%s)" % (stem, w, h, len(data) / 1e6, model), flush=True)

    manifest["images"] = sorted(known.values(), key=lambda m: m["file"])
    if realm:
        # the recipe is where "kept" and "what" are edited after a sheet has been looked at:
        # refresh every row from it, not only the ones fetched now
        for row in known.values():
            sheet = sheets.get(row["id"])
            if sheet:
                for field in ("what", "input", "kept"):
                    if field in sheet:
                        row[field] = sheet[field]
        manifest["images"] = sorted(known.values(), key=lambda m: (m["generated"], m["file"]))
        manifest["note"] = ("Every image generated for this realm since the pick. Originals are not in git: "
                            "Tools/art_originals.py finds one by id.")
    else:
        manifest.setdefault("note", "Concept images for the owner to choose from. Originals are not in git (Tools/art_originals.py).")
    json.dump(manifest, open(manifest_path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    if realm:
        realm_homes.write_pages(realm_homes.realm_table())
    print("\nsaved %d, skipped %d, manifest has %d images" % (saved, skipped, len(manifest["images"])))
    if failed_generations:
        print("generations that failed in Tripo (nothing to download): " + ", ".join(failed_generations))
    if errors:
        print("ERRORS:\n  " + "\n  ".join(errors))
        sys.exit(1)


if __name__ == "__main__":
    main()
