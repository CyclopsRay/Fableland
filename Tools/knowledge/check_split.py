"""Prove the v0.18.2 split of KNOWLEDGE.md into the topic skills.

Passes only if every caveat bullet of the old file (`git show cd3e497:KNOWLEDGE.md`, or --source)
appears exactly once across `.claude/skills/fableland-*/`, word for word, inside a `###` section
whose title is its old section's title word for word; the one section preamble appears once; the
new `KNOWLEDGE.md` holds no caveat section; and its Conventions are the old ones line for line
except the three pointers that said "below" (old lines 107, 194, 197).

Bullets added to the skills after the split are counted, not refused. An old caveat edited later
shows up as missing: that is this check doing its job for the split, not a rule against edits.

    /opt/homebrew/bin/python3 Tools/knowledge/check_split.py [--source FILE]
"""
import argparse, collections, glob, os, subprocess, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from knparse import sections, split_body, caveat_region  # noqa: E402

SOURCE_REV = "cd3e497"
NOTE_PREFIX = "> Part of a mixed section: "
POINTER_LINES = {107, 194, 197}


def trim(xs):
    xs = list(xs)
    while xs and xs[-1].strip() == "":
        xs.pop()
    while xs and xs[0].strip() == "":
        xs.pop(0)
    return xs


def block(lines, title):
    """Lines from the `## <title>` heading up to the next `## ` heading."""
    i = lines.index(title)
    j = i + 1
    while j < len(lines) and not lines[j].startswith("## "):
        j += 1
    return i, lines[i:j]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", help="the old KNOWLEDGE.md (default: git show %s:KNOWLEDGE.md)" % SOURCE_REV)
    a = ap.parse_args()
    root = subprocess.check_output(["git", "rev-parse", "--show-toplevel"], text=True).strip()
    old = open(a.source, encoding="utf-8").read() if a.source else \
        subprocess.check_output(["git", "-C", root, "show", f"{SOURCE_REV}:KNOWLEDGE.md"], text=True)
    lines = old.split("\n")
    s, e = caveat_region(lines)
    secs = list(sections(lines, s, e))
    orig = collections.Counter()
    pre_of = {}
    for sec in secs:
        pre, bl = split_body(sec["body"])
        if pre:
            pre_of[sec["header"]] = "\n".join(pre)
        for b in bl:
            orig[(sec["header"], "\n".join(b))] += 1
    n_orig = sum(orig.values())

    files = sorted(glob.glob(os.path.join(root, ".claude", "skills", "fableland-*", "**", "*.md"), recursive=True))
    skills = sorted({os.path.relpath(f, root).split(os.sep)[2] for f in files})
    found = collections.Counter()
    where = collections.defaultdict(list)
    per_skill = collections.Counter()
    pre_found = collections.Counter()
    bad_pre, notes, parts = [], 0, 0
    for f in files:
        rel = os.path.relpath(f, root)
        skill = rel.split(os.sep)[2]
        for sec in sections(open(f, encoding="utf-8").read().split("\n")):
            parts += 1
            pre, bl = split_body(sec["body"])
            notes += any(x.startswith(NOTE_PREFIX) for x in pre)
            kept = trim(x for x in pre if not x.startswith(NOTE_PREFIX))
            if kept:
                if pre_of.get(sec["header"]) == "\n".join(kept):
                    pre_found[sec["header"]] += 1
                else:
                    bad_pre.append(f"{rel}: {sec['header'][:90]}")
            for b in bl:
                key = (sec["header"], "\n".join(b))
                found[key] += 1
                where[key].append(rel)
                if key in orig:
                    per_skill[skill] += 1

    missing = [k for k in orig if found[k] < orig[k]]
    duplicated = [k for k in orig if found[k] > orig[k]]
    added = sum(c for k, c in found.items() if k not in orig)
    pre_bad = [h for h in pre_of if pre_found[h] != 1] + bad_pre

    new = open(os.path.join(root, "KNOWLEDGE.md"), encoding="utf-8").read().split("\n")
    core_secs = [ln for ln in new if ln.startswith("### ")]
    oi, ob = block(lines, "## Conventions")
    ni, nb = block(new, "## Conventions")
    conv_diff = None if len(ob) != len(nb) else \
        sorted(oi + 1 + k for k, (x, y) in enumerate(zip(ob, nb)) if x != y)
    conv_ok = conv_diff is not None and set(conv_diff) <= POINTER_LINES

    print(f"check_split: KNOWLEDGE.md at {SOURCE_REV if not a.source else a.source} -> .claude/skills/fableland-*")
    print(f"  source: {len(secs)} caveat sections, {n_orig} caveat bullets, {len(pre_of)} section preamble")
    print(f"  skills: {len(skills)}, files: {len(files)}, ### sections or parts: {parts}, "
          f"parts carrying the mixed-section note: {notes}")
    print(f"  old bullets found exactly once, word for word, under their section's title: "
          f"{n_orig - len(missing) - len(duplicated)}/{n_orig}")
    print(f"  missing: {len(missing)}   duplicated: {len(duplicated)}   "
          f"preamble placed once: {sum(1 for h in pre_of if pre_found[h] == 1)}/{len(pre_of)}   "
          f"bullets added since the split: {added}")
    print(f"  core KNOWLEDGE.md: {len(core_secs)} caveat sections; Conventions "
          + ("identical to the old file except lines " + ", ".join(map(str, conv_diff)) if conv_ok
             else f"DIFFER (old {len(ob)} lines, new {len(nb)}; changed: {conv_diff})"))
    print("  per skill (old bullets):")
    for sk in skills:
        print(f"    {sk:32} {per_skill[sk]:5}")
    for k in missing[:20]:
        print("MISSING", k[0][:80], "|", k[1].split("\n")[0][:80])
    for k in duplicated[:20]:
        print("DUPLICATED", k[0][:80], "|", k[1].split("\n")[0][:60], where[k])
    for p in pre_bad[:20]:
        print("PREAMBLE", p[:120])
    ok = not missing and not duplicated and not pre_bad and not core_secs and conv_ok
    print("OK" if ok else "FAILED")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
