"""Parse Fableland caveat files (the old KNOWLEDGE.md, the topic skills) into sections and bullets.

A caveat section is a `### ` heading plus every line after it up to the next heading (`#`, `##`
or `###`) or the end of the file. Inside a section, a line that starts with `- ` at column 0 opens
a top-level bullet; the indented lines after it (and a blank line followed by more indented lines)
are its continuation. Lines before the first bullet are the section's preamble.

Used by `split_knowledge.py` (the v0.18.2 split) and `check_split.py` (its proof).
"""
import re

HEADING = re.compile(r"^(#{1,3}) ")


def sections(lines, start=0, end=None):
    """Yield {"line": 1-based line of the ### heading, "header": that line, "body": [lines]}."""
    end = len(lines) if end is None else end
    cur = None
    for i in range(start, end):
        ln = lines[i]
        m = HEADING.match(ln)
        if m:
            if cur is not None:
                yield cur
                cur = None
            if m.group(1) == "###":
                cur = {"line": i + 1, "header": ln, "body": []}
        elif cur is not None:
            cur["body"].append(ln)
    if cur is not None:
        yield cur


def split_body(body):
    """Return (preamble_lines, [bullet_lines, ...]) for a section body.

    Blank lines between bullets are layout and dropped; a blank line inside a bullet (one followed
    by an indented line) is kept. The preamble is trimmed of blank lines at both ends.
    """
    pre, bullets, cur = [], [], None
    n = len(body)
    for i, ln in enumerate(body):
        if ln.startswith("- "):
            if cur is not None:
                bullets.append(cur)
            cur = [ln]
        elif cur is None:
            pre.append(ln)
        elif ln.startswith((" ", "\t")):
            cur.append(ln)
        elif ln.strip() == "":
            j = i + 1
            while j < n and body[j].strip() == "":
                j += 1
            if j < n and body[j].startswith((" ", "\t")):
                cur.append(ln)
        else:
            cur.append(ln)  # an unindented line after a bullet continues it
    if cur is not None:
        bullets.append(cur)
    while pre and pre[-1].strip() == "":
        pre.pop()
    while pre and pre[0].strip() == "":
        pre.pop(0)
    return pre, bullets


def caveat_region(lines):
    """(start, end) 0-based line indices of the caveats in the old KNOWLEDGE.md."""
    for i, ln in enumerate(lines):
        if ln.startswith("## Caveats"):
            return i + 1, len(lines)
    raise SystemExit("no '## Caveats' heading in the source")
