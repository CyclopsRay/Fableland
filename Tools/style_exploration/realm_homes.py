#!/usr/bin/env python3
"""One art home per realm: `Docs/Art/Realms/<Realm>/`.

The style exploration (2026-11-25) saved all 78 concept previews in one folder,
`Docs/Art/StyleExploration/img/`. Since the picks (2026-11-28) a realm's art has a home of its
own, and everything made for it afterwards is filed there:

    Docs/Art/Realms/<Realm>/
        README.md       this realm's page — written by this tool, never by hand
        concept/        the picked direction's picture(s), and a concept per area as they are made
        explored/       the directions that were tried and not picked
        components/     sheets of pieces separated from a concept (image-to-image) and their variants
        layers/         the backdrop's layer set — one preview per parallax layer
        shots/          captures from the real renderer
        manifest.json   every image generated for the realm since the pick (the ledger)

Realms, picks and status are in `Docs/Art/Realms/realms.json`. Full-size files are not in git:
`Tools/art_originals.py` says where they are.

    realm_homes.py            rewrite every README from realms.json and the manifests
    realm_homes.py --move     first move the exploration's previews into their homes (git mv; safe to repeat)

Needs nothing but the standard library (use /opt/homebrew/bin/python3 on the dev Mac).
"""
from __future__ import annotations

import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
EXPLORATION = os.path.join(ROOT, "Docs", "Art", "StyleExploration")
REALMS = os.path.join(ROOT, "Docs", "Art", "Realms")
KINDS = [("concept", "Concept pictures"), ("components", "Components separated from a concept"),
         ("layers", "The backdrop's layer set"),
         ("variants", "Variants: several of a kind of thing, each whole, for substitution"), ("shots", "Captures")]

sys.path.insert(0, os.path.join(ROOT, "Tools"))
import art_originals  # noqa: E402


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def dump(path, data):
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")


def realm_table():
    return load(os.path.join(REALMS, "realms.json"))


def home_of(code, table=None):
    """Repo-relative folder of a realm's home, by its two-letter code."""
    for r in (table or realm_table())["realms"]:
        if r["code"] == code:
            return os.path.join("Docs", "Art", "Realms", r["folder"])
    return None


def preview_path(image, table):
    """Where an exploration image belongs: `concept/` if it is of the picked direction."""
    realm = next((r for r in table["realms"] if r["code"] == image["world"]), None)
    if realm is None:
        return None
    sub = "concept" if image["id"] == realm["pick"] else "explored"
    return "/".join(["Docs", "Art", "Realms", realm["folder"], sub, image["file"]])


def move(table):
    """Move `StyleExploration/img/*` into the realm homes and record each new path."""
    manifest_path = os.path.join(EXPLORATION, "manifest.json")
    manifest = load(manifest_path)
    moved = 0
    for image in manifest["images"]:
        target = preview_path(image, table)
        if target is None:
            continue
        old = os.path.join(EXPLORATION, "img", image["file"])
        new = os.path.join(ROOT, target)
        if os.path.exists(old) and not os.path.exists(new):
            os.makedirs(os.path.dirname(new), exist_ok=True)
            subprocess.run(["git", "-C", ROOT, "mv", old, new], check=True)
            moved += 1
        image["path"] = target
    manifest["note"] = ("Concept images of the style exploration (2026-11-25). Each preview is filed in its realm's home "
                        "— `path`, relative to the repository — by Tools/style_exploration/realm_homes.py. "
                        "Originals are not in git: Tools/art_originals.py.")
    dump(manifest_path, manifest)
    print("moved %d previews; manifest has %d images with a path" % (moved, len(manifest["images"])))


# ---------------------------------------------------------------------------- pages

def rel(from_folder, repo_path):
    return os.path.relpath(os.path.join(ROOT, repo_path), os.path.join(ROOT, from_folder)).replace(os.sep, "/")


def original_note(image_id):
    hit = art_originals.find(image_id, quiet=True)
    return "yes" if hit else "**missing**"


def prompt_titles():
    prompts = load(os.path.join(EXPLORATION, "prompts.json"))
    return {e["id"]: (e.get("title", ""), e.get("pitch", "")) for e in prompts["entries"]}


def realm_page(realm, exploration, titles):
    folder = "/".join(["Docs", "Art", "Realms", realm["folder"]])
    mine = [im for im in exploration if im["world"] == realm["code"]]
    picked = [im for im in mine if im["id"] == realm["pick"]]
    others = [im for im in mine if im["id"] != realm["pick"]]
    own_path = os.path.join(ROOT, folder, "manifest.json")
    own = load(own_path)["images"] if os.path.exists(own_path) else []

    out = []
    out.append("# %s — art home (`%s`)" % (realm["name"], realm["code"]))
    out.append("")
    out.append("*%s.* Written by `Tools/style_exploration/realm_homes.py` from `../realms.json` and the manifests —" % realm["also"])
    out.append("change those and run the tool; do not edit this page by hand.")
    out.append("")
    liked = (" Also liked: %s." % ", ".join("**%s**" % a for a in realm["also_liked"])) if realm["also_liked"] else ""
    out.append("- **Picked direction:** **%s** — %s (the owner, %s; `../../StyleExploration/PICKS.md`).%s"
               % (realm["pick"], realm["pick_title"], "2026-11-28", liked))
    out.append("- **Status:** %s" % realm["status"])
    if realm.get("areas"):
        out.append("- **Areas:** %s." % "; ".join(realm["areas"]))
    out.append("- **Game art:** `%s`%s" % (realm["tiles"], (" · run-map page `%s`" % realm["overworld_page"]) if realm["overworld_page"] else ""))
    out.append("- **Rules it is painted by:** %s" % ", ".join("`%s`" % d for d in realm["docs"]))
    out.append("- **Full-size files** are not in git. `python3 Tools/art_originals.py <id>` prints where one is; `../README.md` says why.")
    out.append("")
    out.append("## The picked concept")
    out.append("")
    for im in sorted(picked, key=lambda m: (m["variant"], m["file"])):
        title = titles.get(im["id"], ("", ""))[0]
        out.append("![%s](concept/%s)" % (im["file"], im["file"]))
        out.append("")
        out.append("`concept/%s` — %s, %s, %d × %d, generated %s. Full size on disk: %s."
                   % (im["file"], title or im["id"], im["model"], im["size"][0], im["size"][1], im["generated"], original_note(im["file"][:-4])))
        out.append("")
    for kind, heading in KINDS:
        rows = [im for im in own if im.get("kind") == kind]
        if kind == "concept":
            rows = [im for im in rows]
        if not rows:
            continue
        out.append("## %s — made since the pick" % heading if kind == "concept" else "## %s" % heading)
        out.append("")
        out.append("| Preview | Id | What it is | Made from | Model | Kept |")
        out.append("|---|---|---|---|---|---|")
        for im in rows:
            kept = {True: "yes", False: "no", None: "for review"}.get(im.get("kept"), "for review")
            out.append("| [`%s/%s`](%s/%s) | `%s` | %s | %s | %s | %s |"
                       % (kind, im["file"], kind, im["file"], im["id"], im.get("what", ""),
                          ("`%s`" % im["input"]) if im.get("input") else "text only", im["model"], kept))
        out.append("")
    if others:
        out.append("## Explored, not picked")
        out.append("")
        out.append("| Preview | Direction | Model |")
        out.append("|---|---|---|")
        for im in sorted(others, key=lambda m: m["file"]):
            title, pitch = titles.get(im["id"], ("", ""))
            out.append("| [`explored/%s`](explored/%s) | %s — %s | %s |" % (im["file"], im["file"], im["id"], title, im["model"]))
        out.append("")
    if own:
        credits = sum(int(im.get("credits", 0)) for im in own)
        usd = sum(float(im.get("usd") or 0) for im in own)   # pictures made through OpenAI's API
        out.append("## Ledger")
        out.append("")
        out.append("%d images generated for this realm since the pick, %d credits%s. Every prompt as typed, the model, the day and"
                   % (len(own), credits, (" and $%.2f on OpenAI's API" % usd) if usd else ""))
        out.append("the input image are in [`manifest.json`](manifest.json).")
        out.append("")
    if realm.get("elsewhere"):
        out.append("## Filed elsewhere")
        out.append("")
        for where, what in realm["elsewhere"]:
            out.append("- `%s` — %s." % (where, what))
        out.append("")
    return "\n".join(out)


def index_page(table, exploration):
    out = []
    out.append("# Realm art homes")
    out.append("")
    out.append("**One folder per realm.** Everything drawn for a realm's maps is filed in its own home: the concept the owner")
    out.append("picked, a concept for each of its areas, the components separated from those concepts, and the layer set of")
    out.append("its backdrop. Written by `Tools/style_exploration/realm_homes.py`; the facts are in `realms.json`.")
    out.append("")
    out.append("| Realm | Home | Picked direction | Concept | Explored | Since the pick |")
    out.append("|---|---|---|---|---:|---:|")
    for r in table["realms"]:
        mine = [im for im in exploration if im["world"] == r["code"]]
        picked = sorted((im for im in mine if im["id"] == r["pick"]), key=lambda m: (m["variant"], m["file"]))
        own_path = os.path.join(REALMS, r["folder"], "manifest.json")
        own = load(own_path)["images"] if os.path.exists(own_path) else []
        first = picked[0]["file"] if picked else ""
        out.append("| **%s** — %s (`%s`) | [`%s/`](%s/README.md) | **%s** — %s | [`%s`](%s/concept/%s) | %d | %d |"
                   % (r["name"], r["also"], r["code"], r["folder"], r["folder"], r["pick"], r["pick_title"],
                      first, r["folder"], first, len(mine) - len(picked), len(own)))
    out.append("")
    out.append("## What a home holds")
    out.append("")
    out.append("| Folder | Holds |")
    out.append("|---|---|")
    out.append("| `concept/` | the picked direction's picture, and one concept per area of the realm as they are made — what the owner reviews first |")
    out.append("| `explored/` | the directions that were tried and not picked (kept as a record) |")
    out.append("| `components/` | sheets of pieces separated from a concept by image-to-image, and their variants |")
    out.append("| `layers/` | the backdrop's layer set: one preview per parallax layer, far to near |")
    out.append("| `shots/` | captures from the real renderer |")
    out.append("| `manifest.json` | the ledger: every image generated for the realm since the pick — id, kind, model, day, the prompt as typed, the input image, credits, kept or not |")
    out.append("")
    out.append("The method — concept → the owner's review → components → variants → layers — is")
    out.append("`Docs/Art/RealmRepaintPipeline.md`. Game assets themselves live under `Assets/Sprites/`; nothing in this")
    out.append("folder is loaded by the game (it sits under a `.gdignore`).")
    out.append("")
    out.append("## Where the full-size files are")
    out.append("")
    out.append("Previews (JPEG, at most 1600 px) are in git. The full-size PNGs — 1 to 8 MB each, half a gigabyte in all — are")
    out.append("not, and every kit is rebuilt from them. `Tools/art_originals.py` finds one by id, searching in this order:")
    out.append("")
    out.append("1. `$FABLELAND_ART_ORIGINALS`, if the owner sets it;")
    out.append("2. `ArtOriginals/` in the main checkout (beside `.secrets/`; git-ignored, shared by every worktree);")
    out.append("3. `Docs/Art/StyleExploration/_originals/` of the checkout in use;")
    out.append("4. the same folder in any other worktree (read only).")
    out.append("")
    out.append("```bash")
    out.append("/opt/homebrew/bin/python3 Tools/art_originals.py          # the folders, and how many files each holds")
    out.append("/opt/homebrew/bin/python3 Tools/art_originals.py VK-B     # where one image is")
    out.append("```")
    out.append("")
    out.append("Not filed per realm: `Docs/Art/StyleExploration/zone6/` (zone 6's concept art, `Docs/Zone6.gdd`) and")
    out.append("`Docs/Art/StyleExploration/README.md`, `REVIEW.md`, `PICKS.md` (the exploration's brief, review and picks).")
    out.append("")
    return "\n".join(out)


def write_pages(table):
    exploration = load(os.path.join(EXPLORATION, "manifest.json"))["images"]
    titles = prompt_titles()
    for realm in table["realms"]:
        folder = os.path.join(REALMS, realm["folder"])
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, "README.md"), "w", encoding="utf-8") as f:
            f.write(realm_page(realm, exploration, titles))
    with open(os.path.join(REALMS, "README.md"), "w", encoding="utf-8") as f:
        f.write(index_page(table, exploration))
    gd = os.path.join(REALMS, ".gdignore")
    if not os.path.exists(gd):
        open(gd, "w").close()
    print("wrote %d realm pages and the index under Docs/Art/Realms/" % len(table["realms"]))


def main():
    table = realm_table()
    if "--move" in sys.argv:
        move(table)
    write_pages(table)


if __name__ == "__main__":
    main()
