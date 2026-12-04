#!/usr/bin/env python3
"""The dictionary's law, as a tool (Docs/Dictionary.gdd §2).

Every entry under Data/Dictionary/<Kind>/ follows its kind's template in Data/Dictionary/_Templates/:
every key, in the template's order, each of the template's type. A template's values say the type and
the empty value ("not written yet"):

    ""            text                     empty: ""
    null          a reference (or null)    empty: null
    []            a list of text           empty: []
    {...}         an object with these keys, each by the same law
    [{...}]       a list of objects shaped like the one shown
    ["@Ability"]  a list of abilities (Data/Dictionary/_Templates/Ability.json)

Canonical form: 2-space indent, UTF-8 as written (no \\u escapes), "_about" first, a newline at the end.
DictionaryCheck (res://Scenes/Data/DictionaryCheck.tscn) holds every file to it.

    python3 Tools/dictionary/dictionary.py new <kind> <FileName> --id <id> --name <name>
    python3 Tools/dictionary/dictionary.py format [file ...]   # every entry when none is named
    python3 Tools/dictionary/dictionary.py check [file ...]    # report only, writes nothing

`new` writes an empty entry from its template (a protagonist gets its six ability slots). `format`
rewrites a file in canonical form and in its template's order, adding any missing key with its empty
value; it refuses a file with a key the template does not have, or a value of the wrong type.
"""
import argparse
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DICTIONARY = os.path.join(ROOT, "Data", "Dictionary")
TEMPLATES = os.path.join(DICTIONARY, "_Templates")

KINDS = {  # kind -> (folder, template file)
    "protagonist": ("Protagonists", "Protagonist"),
    "boss": ("Bosses", "Boss"),
    "foe": ("Foes", "Foe"),
    "item": ("Items", "Item"),
    "realm": ("Realms", "Realm"),
}
ABILITY = "@Ability"
PROTAGONIST_SLOTS = [("passive", None), ("ba", "attack"), ("skill1", "skill1"), ("skill2", "skill2"),
                     ("ult", "ult"), ("arrival", "switch_protagonist")]


def canonical(obj):
    """The one text a dictionary file may have."""
    return json.dumps(obj, indent=2, ensure_ascii=False) + "\n"


def read_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def template(name):
    return read_json(os.path.join(TEMPLATES, name + ".json"))


def ability_shape():
    """An ability's shape: the Ability template without its own "_about" (an ability has none)."""
    shape = template("Ability")
    shape.pop("_about", None)
    return shape


def empty(shape):
    """The value that means 'not written yet' for a template value."""
    if isinstance(shape, dict):
        return {k: empty(v) for k, v in shape.items()}
    if isinstance(shape, list):
        return []
    if shape is None:
        return None
    return ""


def conform(value, shape, at, problems, fill):
    """The value in the shape's order and types. `fill` adds a missing key with its empty value
    (format); without it a missing key is a problem (check)."""
    if isinstance(shape, dict):
        if not isinstance(value, dict):
            problems.append(f"{at}: must be an object")
            return value
        out = {}
        for key, sub in shape.items():
            if key in value:
                out[key] = conform(value[key], sub, f"{at}.{key}", problems, fill)
            elif fill:
                out[key] = empty(sub)
            else:
                problems.append(f"{at}: missing key '{key}'")
        for key in value:
            if key not in shape:
                problems.append(f"{at}: extra key '{key}'")
        if not fill:
            present = [k for k in value if k in shape]
            wanted = [k for k in shape if k in value]
            if present != wanted:
                problems.append(f"{at}: keys out of order: {', '.join(present)} (the law: {', '.join(wanted)})")
        return out
    if isinstance(shape, list):
        if not isinstance(value, list):
            problems.append(f"{at}: must be a list")
            return value
        if not shape:
            for i, item in enumerate(value):
                if not isinstance(item, str):
                    problems.append(f"{at}[{i}]: must be text")
            return value
        item_shape = ability_shape() if shape[0] == ABILITY else shape[0]
        return [conform(item, item_shape, f"{at}[{i}]", problems, fill) for i, item in enumerate(value)]
    if shape is None:
        if value is not None and not isinstance(value, str):
            problems.append(f"{at}: must be a reference (text or null)")
        return value
    if not isinstance(value, str):
        problems.append(f"{at}: must be text")
    return value


def kind_of(entry, path):
    kind = entry.get("kind") if isinstance(entry, dict) else None
    if kind not in KINDS:
        sys.exit(f"{path}: kind '{kind}' is none of {', '.join(KINDS)}")
    return kind


def entry_files(names):
    if names:
        return [os.path.abspath(n) for n in names]
    files = []
    for folder, _ in KINDS.values():
        d = os.path.join(DICTIONARY, folder)
        files += [os.path.join(d, n) for n in sorted(os.listdir(d)) if n.endswith(".json")]
    return files


def cmd_format(args):
    bad = 0
    for path in entry_files(args.files):
        entry = read_json(path)
        problems = []
        out = conform(entry, template(KINDS[kind_of(entry, path)][1]), "", problems, fill=True)
        if problems:
            bad += 1
            print(f"NOT WRITTEN {os.path.relpath(path, ROOT)}: " + "; ".join(problems))
            continue
        text = canonical(out)
        with open(path, encoding="utf-8") as f:
            before = f.read()
        if text != before:
            with open(path, "w", encoding="utf-8") as f:
                f.write(text)
            print("formatted", os.path.relpath(path, ROOT))
    return 1 if bad else 0


def cmd_check(args):
    bad = 0
    for path in entry_files(args.files):
        with open(path, encoding="utf-8") as f:
            text = f.read()
        entry = json.loads(text)
        problems = []
        conform(entry, template(KINDS[kind_of(entry, path)][1]), "", problems, fill=False)
        if text != canonical(entry):
            problems.append("not in canonical form (run format)")
        if problems:
            bad += 1
            print(f"{os.path.relpath(path, ROOT)}: " + "; ".join(problems))
    print("the law holds" if not bad else f"{bad} file(s) break the law")
    return 1 if bad else 0


def cmd_new(args):
    folder, name = KINDS[args.kind]
    path = os.path.join(DICTIONARY, folder, args.file + ".json")
    if os.path.exists(path):
        sys.exit(f"{os.path.relpath(path, ROOT)} already exists")
    entry = empty(template(name))
    entry["_about"] = (f"Dictionary entry: {args.name} ({args.kind}). Words only; its numbers come from its numbers "
                       f"source. Docs/Dictionary.gdd; Docs/Tech/T60-DATA-FILES.md §5.")
    entry["id"], entry["kind"], entry["name"] = args.id, args.kind, args.name
    if args.kind == "protagonist":
        for slot, action in PROTAGONIST_SLOTS:
            ability = empty(ability_shape())
            ability["slot"], ability["input"], ability["numbers"] = slot, action, slot
            entry["abilities"].append(ability)
    with open(path, "w", encoding="utf-8") as f:
        f.write(canonical(entry))
    print("wrote", os.path.relpath(path, ROOT))
    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    new = sub.add_parser("new", help="write an empty entry from its kind's template")
    new.add_argument("kind", choices=list(KINDS))
    new.add_argument("file", help="the file's name: readable PascalCase, no .json")
    new.add_argument("--id", required=True, help="the id the game uses")
    new.add_argument("--name", required=True, help="the registry's display name, verbatim")
    fmt = sub.add_parser("format", help="rewrite files in canonical form and their template's order")
    fmt.add_argument("files", nargs="*")
    chk = sub.add_parser("check", help="report files that break the law")
    chk.add_argument("files", nargs="*")
    args = parser.parse_args()
    return {"new": cmd_new, "format": cmd_format, "check": cmd_check}[args.command](args)


if __name__ == "__main__":
    sys.exit(main())
