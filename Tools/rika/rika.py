#!/usr/bin/env python3
"""A small client for rika-ai.com's animation API (https://rika-ai.com/en/api/).

Rika turns ONE still sprite (plus, optionally, a middle and an end pose) and a line of
text into a sprite sheet of that character moving. This file is the plumbing only: the
key, the four HTTP calls, the polling, the download and a ledger of what each call cost.
What is asked for lives in a job file (`Tools/rika/jobs/<character>.json`); what is done
with the sheet afterwards lives in `sheet.py`. `Docs/Art/RikaAnimation.md` is the manual.

    /opt/homebrew/bin/python3 Tools/rika/rika.py credits
    /opt/homebrew/bin/python3 Tools/rika/rika.py run pixolotl hurt        # one job, paid
    /opt/homebrew/bin/python3 Tools/rika/rika.py run pixolotl --all       # every job not yet made
    /opt/homebrew/bin/python3 Tools/rika/rika.py job <gen_id>             # look at a job again

The key: `RIKA_API_KEY`, else `<checkout>/.secrets/rika_api_key`, else the main checkout's
(KNOWLEDGE v0.12.22). It is read here, sent to api.rika-ai.com in the `X-API-Key` header
and nowhere else; it is never printed, logged or written to a file.
"""

from __future__ import annotations

import base64
import json
import os
import subprocess
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
BASE_URL = "https://api.rika-ai.com/v1/api"
API_HOST = "api.rika-ai.com"
KEY_NAME = "rika_api_key"
LEDGER = HERE / "ledger.jsonl"


class RikaError(RuntimeError):
    pass


# ── the key ────────────────────────────────────────────────────────────────────────────
def _git(*args: str) -> str | None:
    try:
        out = subprocess.run(["git", "-C", str(REPO), *args], capture_output=True, text=True, timeout=10)
    except (OSError, subprocess.SubprocessError):
        return None
    return out.stdout.strip() if out.returncode == 0 and out.stdout.strip() else None


def key_candidates() -> list[Path]:
    paths = [REPO / ".secrets" / KEY_NAME]
    common = _git("rev-parse", "--path-format=absolute", "--git-common-dir")
    if common:
        paths.append(Path(common).parent / ".secrets" / KEY_NAME)
    return paths


def load_key() -> str:
    env = os.environ.get("RIKA_API_KEY", "").strip()
    if env:
        return env
    for path in key_candidates():
        if path.is_file():
            key = path.read_text(encoding="utf-8").strip()
            if key:
                return key
    raise RikaError("no Rika key: set RIKA_API_KEY or save it as .secrets/" + KEY_NAME +
                    " in the main checkout (KNOWLEDGE v0.12.22)")


def _scrub(text: str, key: str) -> str:
    """Nothing this tool prints may carry the key, whatever the server echoes back."""
    return text.replace(key, "<key>") if key else text


# ── HTTP ───────────────────────────────────────────────────────────────────────────────
def _call(method: str, path: str, body: dict | None = None, timeout: float = 120.0) -> dict:
    key = load_key()
    url = f"{BASE_URL}{path}"
    if urllib.request.urlparse(url).hostname != API_HOST:  # the key goes to one host only
        raise RikaError("refusing to send the key to " + url)
    data = json.dumps(body).encode("utf-8") if body is not None else None
    req = urllib.request.Request(url, data=data, method=method, headers={
        "Content-Type": "application/json",
        "Accept": "application/json",
        "User-Agent": "fableland-rika-tool/1.0",
        "X-API-Key": key,
    })
    try:
        with urllib.request.urlopen(req, timeout=timeout) as res:
            raw = res.read().decode("utf-8", "replace")
    except urllib.error.HTTPError as err:
        detail = err.read().decode("utf-8", "replace")[:600]
        raise RikaError(_scrub(f"{method} {path} -> HTTP {err.code}: {detail}", key)) from None
    except urllib.error.URLError as err:
        raise RikaError(_scrub(f"{method} {path} -> {err.reason}", key)) from None
    try:
        return json.loads(raw)
    except json.JSONDecodeError:
        raise RikaError(_scrub(f"{method} {path} -> not JSON: {raw[:300]}", key)) from None


def credits() -> float:
    return _call("GET", "/credits")["credits"]


def job(gen_id: str) -> dict:
    return _call("GET", f"/jobs/{gen_id}")


def data_uri(png: Path) -> str:
    return "data:image/png;base64," + base64.b64encode(png.read_bytes()).decode("ascii")


def submit(endpoint: str, images: list[Path], params: dict) -> str:
    """POST a generation. `endpoint` is "generate" (V1) or "generate-v2". Returns the gen_id."""
    if endpoint not in ("generate", "generate-v2", "generate-character", "generate-item"):
        raise RikaError("unknown endpoint " + endpoint)
    body = {"image_base64": [data_uri(p) for p in images], "params": params}
    return _call("POST", "/" + endpoint, body, timeout=300.0)["gen_id"]


def wait(gen_id: str, every: float = 10.0, limit: float = 1800.0, quiet: bool = False) -> dict:
    """Poll until the job ends. A failed or timed-out job is refunded by the service."""
    start = time.time()
    last = None
    while True:
        info = job(gen_id)
        state = (info.get("status"), info.get("processing_stage"))
        if state != last and not quiet:
            print(f"  [{time.time() - start:5.0f}s] {state[0]}" + (f" ({state[1]})" if state[1] else ""), flush=True)
            last = state
        if info.get("status") in ("succeeded", "failed"):
            return info
        if time.time() - start > limit:
            raise RikaError(f"job {gen_id} still {info.get('status')} after {limit:.0f}s")
        time.sleep(every)


def download(url: str, dest: Path) -> None:
    """Results are not kept by the service: fetch at once. No key is sent to the CDN."""
    req = urllib.request.Request(url, headers={"User-Agent": "fableland-rika-tool/1.0"})
    with urllib.request.urlopen(req, timeout=300.0) as res:
        blob = res.read()
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_bytes(blob)


def log(entry: dict) -> None:
    """Every paid call leaves a line: what, when, the gen_id, and the balance each side."""
    entry = {"at": time.strftime("%Y-%m-%dT%H:%M:%S%z"), **entry}
    with LEDGER.open("a", encoding="utf-8") as fh:
        fh.write(json.dumps(entry, ensure_ascii=False) + "\n")


# ── jobs ───────────────────────────────────────────────────────────────────────────────
def load_jobs(character: str) -> dict:
    path = HERE / "jobs" / f"{character}.json"
    if not path.is_file():
        raise RikaError(f"no job file {path.relative_to(REPO)}")
    return json.loads(path.read_text(encoding="utf-8"))


def run_job(character: str, name: str, force: bool = False, take: str | None = None) -> Path | None:
    """Make one animation: build the reference, submit, wait, save the raw sheet + its record.

    `take` names a variant ("b", "seed2", …) so a second try does not overwrite the first.
    """
    import sheet as S  # local: the client alone needs no Pillow

    spec = load_jobs(character)
    jobs = spec["jobs"]
    if name not in jobs:
        raise RikaError(f"{character}: no job '{name}' (have: {', '.join(jobs)})")
    j = S.job_of(spec, name)
    j["_name"] = name
    params = j["params"]
    stem = name if not take else f"{name}_{take}"
    out_dir = S.raw_dir(spec, name)
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / ".gdignore").touch()          # provenance, not game art: Godot must not import it
    raw_png = out_dir / f"{stem}.png"
    record = out_dir / f"{stem}.json"
    if raw_png.exists() and not force:
        print(f"{stem}: already made ({raw_png.relative_to(REPO)}); --force to pay for it again")
        return raw_png

    refs = S.build_references(spec, j, out_dir / "_refs", stem)
    before = credits()
    print(f"{stem}: {j['endpoint']}  refs={[p.name for p in refs]}  balance {before:g}")
    gen_id = submit(j["endpoint"], refs, params)
    charged = round(before - credits(), 3)   # taken at submit; given back if the job fails
    print(f"  gen_id {gen_id}  charged {charged:g}")
    log({"event": "submit", "character": character, "job": stem, "endpoint": j["endpoint"],
         "gen_id": gen_id, "balance_before": before, "charged": charged})
    t0 = time.time()
    info = wait(gen_id)
    took = time.time() - t0
    after = credits()
    info_public = {k: info.get(k) for k in (
        "gen_id", "job_type", "status", "animation_version", "processing_stage", "input_params",
        "output_params", "created_at", "updated_at", "error")}
    rec = {
        "character": character, "job": name, "take": take, "endpoint": j["endpoint"],
        "request": {"params": params, "references": [p.name for p in refs], "reference_spec": j.get("reference")},
        "result": info_public, "seconds": round(took, 1),
        # `spent` is what the submit took. With several jobs running at once the balance
        # before and after one job also moves for the others, so it is not used for the price.
        "credits": {"before": before, "after": after, "spent": charged},
    }
    log({"event": info.get("status"), "character": character, "job": stem, "gen_id": gen_id,
         "balance_after": after, "spent": charged, "seconds": round(took, 1)})
    if info.get("status") != "succeeded":
        record.parent.mkdir(parents=True, exist_ok=True)
        record.with_suffix(".failed.json").write_text(json.dumps(rec, indent=2, ensure_ascii=False) + "\n")
        raise RikaError(f"{stem}: job {gen_id} failed: {info.get('error')}")
    outs = info.get("output_images") or []
    if not outs:
        raise RikaError(f"{stem}: job {gen_id} succeeded with no output_images")
    for i, img in enumerate(outs):
        dest = raw_png if i == 0 else out_dir / f"{stem}.{i}.png"
        download(img["url"], dest)
    rec["result"]["outputs"] = len(outs)
    record.write_text(json.dumps(rec, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"  {info.get('status')} in {took:.0f}s, spent {charged:g} credits, balance {after:g}")
    print(f"  -> {raw_png.relative_to(REPO)}")
    return raw_png


def key_check() -> int:
    """Is the key anywhere git would carry it? Compares bytes; prints file names only.

    Looks at every tracked file and every untracked file git would add (ignored files are
    skipped: that is where the key is meant to live), for the key itself and its base64.
    """
    key = load_key().encode("utf-8")
    needles = [key, base64.b64encode(key), base64.b64encode(key).rstrip(b"=")]
    listed = _git("ls-files", "-z", "--cached", "--others", "--exclude-standard") or ""
    hits, seen = [], 0
    for rel in listed.split("\0"):
        path = REPO / rel
        if not rel or not path.is_file():
            continue
        seen += 1
        blob = path.read_bytes()
        if any(n in blob for n in needles):
            hits.append(rel)
    # Every object git holds, on every branch of every worktree, read as one stream: the key
    # is compared here in memory and never becomes a command-line argument.
    in_history = False
    keep = max(len(n) for n in needles)
    proc = subprocess.Popen(["git", "-C", str(REPO), "cat-file", "--batch-all-objects", "--batch", "--unordered"],
                            stdout=subprocess.PIPE)
    tail = b""
    while True:
        chunk = proc.stdout.read(1 << 22)
        if not chunk:
            break
        buf = tail + chunk
        if any(n in buf for n in needles):
            in_history = True
        tail = buf[-keep:]
    proc.wait()
    print(f"key check: {seen} files read, {len(hits)} contain the key" + (", and git's object store does" if in_history else ", git's object store clean"))
    for rel in hits:
        print("  KEY FOUND IN " + rel)
    return 1 if hits or in_history else 0


def main(argv: list[str]) -> int:
    if len(argv) < 2 or argv[1] in ("-h", "--help"):
        print(__doc__)
        return 0
    cmd = argv[1]
    try:
        if cmd == "credits":
            print(f"balance: {credits():g} credits")
        elif cmd == "keycheck":
            return key_check()
        elif cmd == "job":
            info = job(argv[2])
            info.pop("input_images", None)
            print(json.dumps(info, indent=2, ensure_ascii=False))
        elif cmd == "run":
            character = argv[2]
            rest = argv[3:]
            force = "--force" in rest
            take = None
            if "--take" in rest:
                take = rest[rest.index("--take") + 1]
            names = [a for a in rest if not a.startswith("--") and a != take]
            if "--all" in rest:
                names = list(load_jobs(character)["jobs"])
            if not names:
                raise RikaError("name a job, or --all")
            for name in names:
                run_job(character, name, force=force, take=take)
        else:
            raise RikaError("unknown command " + cmd)
    except RikaError as err:
        print("rika: " + str(err), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
