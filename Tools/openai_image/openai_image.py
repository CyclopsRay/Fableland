#!/usr/bin/env python3
"""Make pictures with GPT Image 2.5 through OpenAI's API, filed like the Tripo pictures.

Tripo Studio's "GPT Image 2.5" is OpenAI's model. This tool calls it directly: about $0.04 for
a 16:9 picture at high quality, against Tripo's 20 credits ($0.13-0.20). It reads the same
recipe files as `Tools/style_exploration/fetch_tripo_images.py`, attaches each sheet's `input`
picture, and files the result the same way: the full-size PNG where `Tools/art_originals.py`
says, a JPEG preview and a manifest row in the realm's home (`--realm VK`) or under
`Docs/Art/StyleExploration/<set>/` (`--set NAME`, default `api`). `Docs/Art/OpenAIImages.md`
is the manual.

    PY=/opt/homebrew/bin/python3; T=Tools/openai_image/openai_image.py
    $PY $T check                                    # does the key work? (free)
    $PY $T plan  RECIPE [ID ...] [--all]            # what would be sent and what it would cost (no key)
    $PY $T run   RECIPE ID [ID ...] --realm VK      # paid, now
    $PY $T one   --id X-TEST --prompt "..." [--input VK-B] [--aspect 16:9]
    $PY $T batch submit RECIPE --all --realm VK     # half price, back within 24 h
    $PY $T batch status [BATCH_ID]
    $PY $T batch fetch BATCH_ID
    $PY $T keycheck                                 # is the key anywhere git would carry it?
    $PY $T file  RECIPE ID=PICTURE.png ... --realm KH --made-by "GPT-6.2 (ChatGPT app)" --source "..."
                                                    # file a picture made elsewhere (free, no key)

The key: `OPENAI_API_KEY`, else `<checkout>/.secrets/openai_api_key`, else the main checkout's
(KNOWLEDGE v0.12.22). It is sent to api.openai.com only, and never printed, logged or written.
Prices and the output-token formula below were read from developers.openai.com on 2026-12-01.
"""

from __future__ import annotations

import argparse
import base64
import concurrent.futures as cf
import json
import math
import os
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent.parent
TOOLS = REPO / "Tools"
EXPLORATION = REPO / "Docs" / "Art" / "StyleExploration"
STATE = Path(os.environ.get("OPENAI_IMAGE_STATE") or HERE)   # the ledger and batch records (a test moves them)
LEDGER = STATE / "ledger.jsonl"
BATCHES = STATE / "batches"

API_HOST = "api.openai.com"
BASE_URL = os.environ.get("OPENAI_IMAGE_BASE_URL", "https://api.openai.com/v1").rstrip("/")
TEST_HOSTS = ("127.0.0.1", "localhost")
KEY_NAME = "openai_api_key"
USER_AGENT = "image-tool/1.0"

sys.path.insert(0, str(TOOLS))
sys.path.insert(0, str(TOOLS / "style_exploration"))
import art_originals  # noqa: E402

# ── models, prices, sizes ──────────────────────────────────────────────────────────────
MODELS = {"sunburst": "gpt-image-2.5-sunburst", "flare": "gpt-image-2.5-flare"}
DEFAULT_MODEL = MODELS["sunburst"]   # built for precise edits: most of our sheets edit an attached picture
DEFAULT_QUALITY = "high"             # "auto" may bill at the top setting

# USD per million tokens (developers.openai.com/api/docs/pricing, 2026-12-01). The Batch API
# charges half. OpenAI lists no text-output rate for image models; $10 is fal's figure.
_RATES = {"text_in": 5.00, "image_in": 8.00, "image_out": 30.00, "text_out": 10.00}
PRICES = {"gpt-image-2.6": _RATES, "gpt-image-2.5": _RATES, "gpt-image-2": _RATES}
BATCH_FACTOR = 0.5

# Output tokens per picture: the formula of the calculator in OpenAI's image generation guide
# (GptImageTokenCalculator). It reproduces the published figures: 1792 x 1024 at high is 1243
# tokens ($0.037), 1024 x 1024 at low is 196 ($0.006).
_GRID_25 = {"low": 16, "medium": 24, "high": 48, "xhigh": 64, "max": 96}
GRID = {"gpt-image-2": {"low": 16, "medium": 48, "high": 96}, "gpt-image-2.5": _GRID_25, "gpt-image-2.6": _GRID_25}
SCALE_26 = {"low": 4.2, "medium": 3.3, "high": 1.0, "xhigh": 1.0, "max": 1.0}
QUALITIES = ("low", "medium", "high", "xhigh", "max", "auto")

# Input pictures are billed as image input tokens; OpenAI publishes no formula for these models.
# Measured 2026-12-02: a 1792 x 1024 input picture is 1479 tokens. The ledger's average replaces
# this once the ledger holds a real edit.
REF_TOKENS_GUESS = 1479

# The sizes Tripo's aspect buttons returned (16:9 came back 1792 x 1024), so a sheet made here
# is cut by the same code as one made there. A sheet may name its own "size": "1920x1072".
ASPECTS = {"16:9": (1792, 1024), "9:16": (1024, 1792), "1:1": (1024, 1024), "4:3": (1536, 1152),
           "3:4": (1152, 1536), "3:2": (1536, 1024), "2:3": (1024, 1536)}
MAX_DATA_URL = 20_971_520   # characters, per input picture
MAX_REFS = 16
MAX_PROMPT = 32_000
BATCH_FILE_LIMIT = 190_000_000   # the Batch API takes input files up to 200 MB
# Billing errors: no retry can help, and nothing else in the run can work. A prepaid account
# that has run dry answers credit_balance_exhausted (help.openai.com, prepaid billing).
BILLING_CODES = ("insufficient_quota", "billing_hard_limit_reached", "billing_not_active", "credit_balance_exhausted")


class ToolError(RuntimeError):
    pass


class ApiError(ToolError):
    def __init__(self, status: int, code: str, message: str, request_id: str | None = None, detail: dict | None = None):
        super().__init__(f"HTTP {status} {code}: {message}")
        self.status, self.code, self.message, self.request_id, self.detail = status, code, message, request_id, detail or {}

    @property
    def fatal(self) -> bool:
        """Nothing else in this run can work: a bad key, an unverified organisation, no money."""
        return self.status in (401, 403) or self.code in BILLING_CODES

    def hint(self) -> str:
        text = self.message.lower()
        if self.status == 401:
            return "the key was refused: make a new one on platform.openai.com and save it again"
        if "verif" in text:
            return ("OpenAI wants the organisation verified before GPT Image models work: platform.openai.com → "
                    "Settings → Organization → General → Verify (the owner's ID check)")
        if self.code in BILLING_CODES:
            return ("no prepaid credit left, or a spending limit is reached: top up at platform.openai.com → "
                    "Settings → Billing → Add to credit balance (a few minutes to show)")
        if self.code == "moderation_blocked":
            stage = (self.detail.get("moderation_details") or {}).get("moderation_stage", "")
            return ("the safety filter stopped it%s; reword the prompt (on Tripo, 'drawing mistakes' got past "
                    "where 'anatomy' did not)" % (" at the " + stage if stage else ""))
        return ""


def family(model: str) -> str:
    for fam in ("gpt-image-2.6", "gpt-image-2.5", "gpt-image-2"):
        if model.startswith(fam):
            return fam
    raise ToolError(f"{model}: not a GPT Image 2 model this tool knows the prices of")


def model_id(name: str) -> str:
    return MODELS.get(name.lower(), name)


def display_name(model: str) -> str:
    """'gpt-image-2.5-sunburst' -> 'GPT Image 2.5 Sunburst', as the manifests name a model."""
    version = family(model).split("-")[-1]
    tier = "Sunburst" if "sunburst" in model else "Flare" if "flare" in model else ""
    return ("GPT Image %s %s" % (version, tier)).strip()


def output_tokens(model: str, w: int, h: int, quality: str) -> int:
    fam = family(model)
    grid = GRID[fam]
    if quality == "auto":
        quality = max(grid, key=grid.get)    # auto may cost as much as the top setting
    if quality not in grid:
        raise ToolError(f"{model} has no quality '{quality}' (it has {', '.join(grid)})")
    o = grid[quality]
    s = o / (max(w, h) / min(w, h))
    c = math.floor(s)
    d = c + c % 2 if s - c == 0.5 else math.floor(s + 0.5)
    tokens = math.ceil(o * d * (2e6 + w * h) / 4e6)
    return math.ceil(tokens * SCALE_26[quality]) if fam == "gpt-image-2.6" else tokens


def cost_usd(model: str, usage: dict, batch: bool = False) -> float:
    """What a response's `usage` costs."""
    rate = PRICES[family(model)]
    inp = usage.get("input_tokens_details") or {}
    out = usage.get("output_tokens_details") or {}
    text_in = inp.get("text_tokens", 0) if inp else usage.get("input_tokens", 0)
    image_in = inp.get("image_tokens", 0)
    image_out = out.get("image_tokens", 0) if out else usage.get("output_tokens", 0)
    text_out = out.get("text_tokens", 0)
    usd = (text_in * rate["text_in"] + image_in * rate["image_in"] + image_out * rate["image_out"]
           + text_out * rate["text_out"]) / 1e6
    return usd * (BATCH_FACTOR if batch else 1.0)


def parse_size(text: str) -> tuple[int, int]:
    try:
        w, h = (int(v) for v in text.lower().split("x"))
    except ValueError:
        raise ToolError(f"size '{text}': write it WIDTHxHEIGHT, e.g. 1792x1024") from None
    return w, h


def size_problems(w: int, h: int) -> tuple[list[str], list[str]]:
    """(errors, warnings) for a requested size, by the API's rules for GPT Image 2.5."""
    errors, warnings = [], []
    if w % 16 or h % 16:
        errors.append("width and height must be multiples of 16")
    if max(w, h) > 3 * min(w, h):
        errors.append("the aspect ratio must be between 1:3 and 3:1")
    if not 655_360 <= w * h <= 8_294_400:
        errors.append("the picture must have between 655,360 and 8,294,400 pixels")
    if max(w, h) > 3840:
        errors.append("no edge may exceed 3840 pixels")
    if w * h > 2560 * 1440:
        warnings.append("above 2560 x 1440 is experimental for GPT Image 2.5")
    return errors, warnings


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


def _host() -> str:
    parsed = urllib.parse.urlparse(BASE_URL)
    host = parsed.hostname or ""
    if host == API_HOST and parsed.scheme != "https":
        raise ToolError("api.openai.com must be reached over https")
    if host != API_HOST and host not in TEST_HOSTS:
        raise ToolError("OPENAI_IMAGE_BASE_URL may only be https://api.openai.com/v1 or a test server on this Mac")
    return host


def load_key() -> tuple[str, str]:
    """(key, where it was found). The key file is only ever sent to api.openai.com."""
    host = _host()
    env = os.environ.get("OPENAI_API_KEY", "").strip()
    if env:
        return env, "OPENAI_API_KEY"
    if host != API_HOST:
        raise ToolError("a test server gets OPENAI_API_KEY from the environment, never the key file")
    for path in key_candidates():
        if path.is_file():
            key = path.read_text(encoding="utf-8").strip()
            if key:
                return key, str(path)
    raise ToolError("no OpenAI key: save it as .secrets/" + KEY_NAME + " in the main checkout "
                    "(folder 700, file 600; KNOWLEDGE v0.12.22), or set OPENAI_API_KEY")


def _scrub(text: str, key: str) -> str:
    """Nothing this tool prints may carry the key, whatever a server echoes back."""
    return text.replace(key, "<key>") if key else text


# ── HTTP ───────────────────────────────────────────────────────────────────────────────
def _retry_after(headers) -> float | None:
    try:
        value = headers.get("retry-after") if headers else None
        return min(120.0, float(value)) if value else None
    except (TypeError, ValueError):
        return None


def request(method: str, path: str, *, json_body: dict | None = None, data: bytes | None = None,
            content_type: str | None = None, timeout: float = 120.0, raw: bool = False):
    """One API call -> (parsed JSON or bytes, request id). Retries what the server calls passing
    (429 for rate, 5xx). A POST is not re-sent after a dropped connection: it may have run and
    been billed. A GET is."""
    key, _ = load_key()
    body = json.dumps(json_body).encode("utf-8") if json_body is not None else data
    headers = {"Authorization": "Bearer " + key, "User-Agent": USER_AGENT, "Accept": "application/json"}
    if json_body is not None:
        headers["Content-Type"] = "application/json"
    elif content_type:
        headers["Content-Type"] = content_type
    delays = (4, 12, 30, 60)
    for attempt in range(len(delays) + 1):
        req = urllib.request.Request(BASE_URL + path, data=body, method=method, headers=headers)
        try:
            with urllib.request.urlopen(req, timeout=timeout) as res:
                blob = res.read()
                rid = res.headers.get("x-request-id")
        except urllib.error.HTTPError as err:
            text = err.read().decode("utf-8", "replace")
            rid = err.headers.get("x-request-id") if err.headers else None
            try:
                detail = json.loads(text).get("error") or {}
            except (ValueError, AttributeError):
                detail = {"message": text[:300]}
            code = str(detail.get("code") or detail.get("type") or "")
            passing = err.code in (408, 429, 500, 502, 503, 504) and code not in BILLING_CODES
            if passing and attempt < len(delays):
                wait = _retry_after(err.headers) or delays[attempt]
                print(f"    HTTP {err.code} {code} — trying again in {wait:.0f} s", file=sys.stderr, flush=True)
                time.sleep(wait)
                continue
            raise ApiError(err.code, code, _scrub(str(detail.get("message") or text[:300]), key), rid, detail) from None
        except (urllib.error.URLError, OSError) as err:
            if method == "GET" and attempt < len(delays):
                time.sleep(delays[attempt])
                continue
            reason = getattr(err, "reason", err)
            raise ToolError(_scrub(f"{method} {path}: {reason} (a POST is not re-sent: it may have been billed)", key)) from None
        if raw:
            return blob, rid
        try:
            return json.loads(blob.decode("utf-8")), rid
        except ValueError:
            raise ToolError(_scrub(f"{method} {path}: the answer is not JSON: {blob[:200]!r}", key)) from None
    raise ToolError("unreachable")


def upload_file(payload: bytes, filename: str, purpose: str) -> dict:
    """POST /files as multipart/form-data (the Batch API reads its requests from a file)."""
    boundary = "----image-tool-" + uuid.uuid4().hex
    head = (f'--{boundary}\r\nContent-Disposition: form-data; name="purpose"\r\n\r\n{purpose}\r\n'
            f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{filename}"\r\n'
            f'Content-Type: application/octet-stream\r\n\r\n').encode("utf-8")
    data = head + payload + f"\r\n--{boundary}--\r\n".encode("utf-8")
    answer, _ = request("POST", "/files", data=data, content_type="multipart/form-data; boundary=" + boundary,
                        timeout=600.0)
    return answer


# ── recipes and jobs ───────────────────────────────────────────────────────────────────
def load_recipe(path: str) -> dict:
    """id -> sheet, prompts expanded from the recipe's blocks (the format of fetch_tripo_images.py)."""
    file = Path(path) if Path(path).is_absolute() else REPO / path
    if not file.is_file():
        raise ToolError(f"no recipe {path}")
    data = json.loads(file.read_text(encoding="utf-8"))
    if "sheets" not in data:
        raise ToolError(f"{path} has no \"sheets\": this tool reads recipe files ({{\"blocks\", \"sheets\"}})")
    blocks = data.get("blocks", {})
    sheets = {}
    for sheet_id, sheet in data["sheets"].items():
        try:
            prompt = sheet["prompt"].format(**blocks)
        except (KeyError, IndexError) as err:
            raise ToolError(f"{path}: {sheet_id}'s prompt names a block that is not there: {err}") from None
        sheets[sheet_id] = dict(sheet, prompt=prompt, recipe=str(file.relative_to(REPO)) if REPO in file.parents else str(file))
    return sheets


def as_list(value) -> list[str]:
    if not value:
        return []
    return [value] if isinstance(value, str) else [str(v) for v in value]


def resolve_ref(ref: str) -> Path:
    """An input picture: a path (from the repo root, or absolute), else an image id that
    Tools/art_originals.py can find (a Tripo picture made earlier, e.g. VKC-VK-TOWN-A)."""
    path = Path(ref).expanduser()
    if not path.is_absolute():
        path = REPO / ref
    if path.is_file():
        return path
    hit = art_originals.find(ref, quiet=True)
    if hit:
        return Path(hit)
    raise ToolError(f"input '{ref}': no such file, and no original with that id (python3 Tools/art_originals.py {ref})")


def show_path(path: Path) -> str:
    try:
        return str(path.relative_to(REPO))
    except ValueError:
        return str(path)


def pick_size(args, sheet: dict) -> tuple[int, int]:
    if args.size:
        return parse_size(args.size)
    if sheet.get("size"):
        return parse_size(str(sheet["size"]))
    aspect = args.aspect or sheet.get("aspect") or "1:1"
    if aspect not in ASPECTS:
        raise ToolError(f"aspect '{aspect}': use one of {', '.join(ASPECTS)} or --size WxH")
    return ASPECTS[aspect]


def make_job(args, sheet_id: str, sheet: dict, refs: list[str]) -> dict:
    w, h = pick_size(args, sheet)
    errors, warnings = size_problems(w, h)
    if errors:
        raise ToolError(f"{sheet_id}: {w}x{h} — " + "; ".join(errors))
    for warning in warnings:
        print(f"  note: {sheet_id}: {w}x{h} — {warning}")
    prompt = sheet["prompt"]
    if len(prompt) > MAX_PROMPT:
        raise ToolError(f"{sheet_id}: the prompt is {len(prompt)} characters; the API takes {MAX_PROMPT}")
    paths = [resolve_ref(r) for r in refs]
    if len(paths) > MAX_REFS:
        raise ToolError(f"{sheet_id}: {len(paths)} input pictures; the API takes {MAX_REFS}")
    base = sheet_id + ("-" + args.take if args.take else "")
    model = model_id(args.model)
    family(model)
    if args.quality not in QUALITIES:
        raise ToolError(f"quality '{args.quality}': one of {', '.join(QUALITIES)}")
    return {
        "sheet": sheet_id, "stems": [base] + [f"{base}-{k}" for k in range(2, args.n + 1)],
        "prompt": prompt, "refs": [str(p) for p in paths], "input": ", ".join(refs),
        "size": [w, h], "model": model, "quality": args.quality, "n": args.n,
        "moderation": args.moderation, "background": args.background,
        "kind": sheet.get("kind") or args.kind, "what": sheet.get("what", ""), "kept": sheet.get("kept"),
        "recipe": sheet.get("recipe", ""),
    }


def already_made(stem: str) -> Path | None:
    hit = art_originals.find(stem, quiet=True)
    return Path(hit) if hit else None


def recipe_jobs(args) -> list[dict]:
    sheets = load_recipe(args.recipe)
    if args.ids and args.all:
        raise ToolError("name sheets or say --all, not both")
    if args.ids:
        missing = [i for i in args.ids if i not in sheets]
        if missing:
            raise ToolError(f"not in {args.recipe}: {', '.join(missing)}")
        chosen = list(args.ids)
    elif args.all:
        chosen = [i for i, s in sheets.items() if not s.get("superseded")]
    else:
        raise ToolError("name the sheets to make, or --all (every sheet not yet made and not superseded)")
    jobs = []
    for sheet_id in chosen:
        job = make_job(args, sheet_id, sheets[sheet_id], as_list(sheets[sheet_id].get("input")))
        made = [s for s in job["stems"] if already_made(s)]
        if made and not args.force:
            print(f"  skip {sheet_id}: already made ({', '.join(made)}; --force to make it again, --take NAME for a variant)")
            continue
        jobs.append(job)
    return jobs


def one_job(args) -> list[dict]:
    prompt = args.prompt
    if args.prompt_file:
        prompt = Path(args.prompt_file).read_text(encoding="utf-8").strip()
    if not prompt:
        raise ToolError("give --prompt TEXT or --prompt-file FILE")
    sheet = {"prompt": prompt, "what": args.what or ""}
    job = make_job(args, args.id, sheet, args.input or [])
    made = [s for s in job["stems"] if already_made(s)]
    if made and not args.force:
        raise ToolError(f"{args.id} is already made ({', '.join(made)}); --force to replace it, --take NAME for a variant")
    return [job]


# ── estimates ──────────────────────────────────────────────────────────────────────────
def ledger_entries() -> list[dict]:
    if not LEDGER.is_file():
        return []
    entries = []
    for line in LEDGER.read_text(encoding="utf-8").splitlines():
        try:
            entries.append(json.loads(line))
        except ValueError:
            continue
    return entries


def ref_tokens() -> tuple[int, bool]:
    """Image input tokens per attached picture: learnt from the ledger once it holds a real edit."""
    tokens = pictures = 0
    for entry in ledger_entries():
        image_in = ((entry.get("usage") or {}).get("input_tokens_details") or {}).get("image_tokens")
        if entry.get("status") == "ok" and entry.get("refs") and image_in and not entry.get("test"):
            tokens += image_in
            pictures += len(entry["refs"])
    return (round(tokens / pictures), True) if pictures else (REF_TOKENS_GUESS, False)


def estimate(job: dict, per_ref: int) -> float:
    rate = PRICES[family(job["model"])]
    out = output_tokens(job["model"], job["size"][0], job["size"][1], job["quality"]) * job["n"]
    text_in = math.ceil(len(job["prompt"]) / 4)
    image_in = per_ref * len(job["refs"])
    return (text_in * rate["text_in"] + image_in * rate["image_in"] + out * rate["image_out"]) / 1e6


def print_plan(jobs: list[dict], per_ref: int, learnt: bool) -> float:
    print(f"  {'sheet':<30} {'call':<5} {'size':<10} {'quality':<8} {'model':<23} {'in':>3} {'n':>2} {'est. $':>8}")
    total = 0.0
    for job in jobs:
        usd = estimate(job, per_ref)
        total += usd
        call = "edit" if job["refs"] else "new"
        print(f"  {job['stems'][0]:<30} {call:<5} {job['size'][0]}x{job['size'][1]:<5} {job['quality']:<8} "
              f"{job['model']:<23} {len(job['refs']):>3} {job['n']:>2} {usd:>8.4f}")
    pictures = sum(j["n"] for j in jobs)
    how = (f"input pictures at {per_ref} tokens each, the ledger's average" if learnt
           else f"input pictures at {per_ref} tokens each, as measured on 2026-12-02")
    print(f"  {pictures} picture{'s' if pictures != 1 else ''}: estimated ${total:.2f} now, "
          f"${total * BATCH_FACTOR:.2f} as a batch ({how})")
    if any(j["quality"] == "auto" for j in jobs):
        print("  note: quality auto is estimated at the top setting; the bill may be lower")
    return total


# ── filing a picture ───────────────────────────────────────────────────────────────────
def where_of(args) -> dict:
    if getattr(args, "realm", None) and getattr(args, "set", None):
        raise ToolError("--realm or --set, not both")
    if getattr(args, "realm", None):
        import realm_homes
        if realm_homes.home_of(args.realm) is None:
            raise ToolError(f"--realm {args.realm}: no such realm in Docs/Art/Realms/realms.json")
        return {"realm": args.realm}
    return {"set": getattr(args, "set", None) or "api"}


def update_manifest(path: Path, row: dict, realm: bool) -> None:
    manifest = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {"images": []}
    known = {m["file"]: m for m in manifest["images"]}
    known[row["file"]] = row
    if realm:
        manifest["images"] = sorted(known.values(), key=lambda m: (m.get("generated", ""), m["file"]))
        manifest["note"] = ("Every image generated for this realm since the pick. Originals are not in git: "
                            "Tools/art_originals.py finds one by id.")
    else:
        manifest["images"] = sorted(known.values(), key=lambda m: m["file"])
        manifest.setdefault("note", "Pictures made through OpenAI's API (Tools/openai_image/openai_image.py). "
                                    "Originals are not in git (Tools/art_originals.py).")
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8") as fh:
        json.dump(manifest, fh, ensure_ascii=False, indent=1)


def file_picture(png: bytes, job: dict, stem: str, variant: int, where: dict, *, usd: float,
                 request_id: str | None, mode: str) -> tuple[int, int]:
    """Save the original, its preview and its manifest row, as fetch_tripo_images.py does."""
    from PIL import Image
    import fetch_tripo_images as tripo

    originals = Path(art_originals.home())
    originals.mkdir(parents=True, exist_ok=True)
    original = originals / (stem + ".png")
    original.write_bytes(png)
    im = tripo.preview_rgb(str(original))
    w, h = im.size
    limit = 1600 if w >= h * 1.2 else 1100
    if max(w, h) > limit:
        scale = limit / float(max(w, h))
        im = im.resize((round(w * scale), round(h * scale)), Image.LANCZOS)
    parts = job["sheet"].split("-")
    row = {
        "file": stem + ".jpg", "original": "_originals/" + stem + ".png", "id": job["sheet"],
        "world": parts[1] if len(parts) > 2 else parts[0], "letter": parts[-1],
        "model": job.get("made_by") or display_name(job["model"]), "variant": variant, "size": [w, h], "bytes": len(png),
        "generated": time.strftime("%Y-%m-%d %H:%M"),
        "source": job.get("source") or "OpenAI API (%s) / %s / quality %s%s" % (
            mode, job["model"], job["quality"], " / " + request_id if request_id else ""),
        "prompt": job["prompt"], "usd": round(usd, 4),
    }
    if "realm" in where:
        import realm_homes
        home = realm_homes.home_of(where["realm"])
        kind = job.get("kind") or "components"
        img_dir = REPO / home / kind
        row.update({"kind": kind, "what": job.get("what", ""), "input": job.get("input", ""), "credits": 0,
                    "kept": job.get("kept"), "path": "/".join([home.replace(os.sep, "/"), kind, stem + ".jpg"]),
                    "original": stem + ".png"})
        manifest = REPO / home / "manifest.json"
    else:
        img_dir = EXPLORATION / where["set"] / "img"
        manifest = EXPLORATION / where["set"] / "manifest.json"
    img_dir.mkdir(parents=True, exist_ok=True)
    im.save(img_dir / (stem + ".jpg"), "JPEG", quality=86, optimize=True, progressive=True)
    update_manifest(manifest, row, "realm" in where)
    return w, h


def log(entry: dict) -> None:
    """Every paid call leaves a line: what, the usage, the dollars, the request id."""
    entry = {"at": time.strftime("%Y-%m-%dT%H:%M:%S%z"), **entry}
    if os.environ.get("OPENAI_IMAGE_BASE_URL"):
        entry["test"] = True
    STATE.mkdir(parents=True, exist_ok=True)
    with LEDGER.open("a", encoding="utf-8") as fh:
        fh.write(json.dumps(entry, ensure_ascii=False) + "\n")


def finish(where: dict) -> None:
    if "realm" in where:
        import realm_homes
        realm_homes.write_pages(realm_homes.realm_table())


# ── live calls ─────────────────────────────────────────────────────────────────────────
def request_body(job: dict, inline_refs: bool = True) -> tuple[str, dict]:
    """(endpoint, JSON body) — the same body a live call and a batch line send."""
    body = {"model": job["model"], "prompt": job["prompt"], "size": "%dx%d" % tuple(job["size"]),
            "quality": job["quality"], "n": job["n"], "output_format": "png"}
    if job.get("moderation") and job["moderation"] != "auto":
        body["moderation"] = job["moderation"]
    if job.get("background"):
        body["background"] = job["background"]
    if not job["refs"]:
        return "/images/generations", body
    body["images"] = [{"image_url": data_url(Path(p))} for p in job["refs"]]
    return "/images/edits", body


def data_url(path: Path) -> str:
    mime = {".png": "image/png", ".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".webp": "image/webp"}.get(path.suffix.lower())
    if not mime:
        raise ToolError(f"{path.name}: the API takes PNG, JPEG or WebP pictures")
    text = "data:%s;base64,%s" % (mime, base64.b64encode(path.read_bytes()).decode("ascii"))
    if len(text) > MAX_DATA_URL:
        raise ToolError(f"{path.name}: {len(text) / 1e6:.1f} MB as text; the API takes {MAX_DATA_URL / 1e6:.0f} MB")
    return text


def call(job: dict) -> tuple[dict, str | None, float]:
    endpoint, body = request_body(job)
    start = time.time()
    answer, rid = request("POST", endpoint, json_body=body, timeout=600.0)
    return answer, rid, time.time() - start


def describe_usage(usage: dict) -> str:
    inp = usage.get("input_tokens_details") or {}
    return "in %s txt + %s img, out %s" % (inp.get("text_tokens", usage.get("input_tokens", "?")),
                                          inp.get("image_tokens", 0), usage.get("output_tokens", "?"))


def run_live(jobs: list[dict], where: dict, args) -> int:
    per_ref, learnt = ref_tokens()
    total = print_plan(jobs, per_ref, learnt)
    if not jobs:
        print("  nothing to make")
        return 0
    if total > args.max_usd:
        raise ToolError(f"the estimate, ${total:.2f}, is over --max-usd {args.max_usd:.2f}; raise it to go ahead")
    load_key()
    est = {id(j): estimate(j, per_ref) for j in jobs}
    spent, made, failed, unstarted = 0.0, 0, [], []
    pending = list(jobs)
    with cf.ThreadPoolExecutor(max_workers=max(1, args.workers)) as pool:
        running: dict = {}
        while pending or running:
            while pending and len(running) < max(1, args.workers):
                job = pending[0]
                if spent + sum(est[id(j)] for j in running.values()) + est[id(job)] > args.max_usd:
                    unstarted = [j["sheet"] for j in pending]
                    pending.clear()
                    break
                running[pool.submit(call, pending.pop(0))] = job
            if not running:
                break
            done, _ = cf.wait(list(running), return_when=cf.FIRST_COMPLETED)
            for fut in done:
                job = running.pop(fut)
                try:
                    answer, rid, seconds = fut.result()
                except ApiError as err:
                    failed.append(job["sheet"])
                    log({"mode": "live", "status": "failed", "sheet": job["sheet"], "stems": job["stems"],
                         "model": job["model"], "quality": job["quality"], "size": job["size"],
                         "refs": [Path(r).name for r in job["refs"]], "error": str(err), "request_id": err.request_id})
                    print(f"  FAILED {job['sheet']}: {err}" + (f"\n         {err.hint()}" if err.hint() else ""), flush=True)
                    if err.fatal:
                        unstarted += [j["sheet"] for j in pending]
                        pending.clear()
                    continue
                except ToolError as err:
                    failed.append(job["sheet"])
                    print(f"  FAILED {job['sheet']}: {err}", flush=True)
                    continue
                usage = answer.get("usage") or {}
                usd = cost_usd(job["model"], usage)
                spent += usd
                pictures = answer.get("data") or []
                saved = []
                for k, item in enumerate(pictures[:len(job["stems"])]):
                    if not item.get("b64_json"):
                        continue
                    w, h = file_picture(base64.b64decode(item["b64_json"]), job, job["stems"][k], k, where,
                                        usd=usd / max(1, len(pictures)), request_id=rid, mode="live")
                    saved.append(job["stems"][k])
                    made += 1
                    print(f"  saved {job['stems'][k]:<30} {w}x{h}  ${usd / max(1, len(pictures)):.4f}  "
                          f"({describe_usage(usage)})  {seconds:.0f} s", flush=True)
                log({"mode": "live", "status": "ok" if saved else "empty", "sheet": job["sheet"], "stems": saved,
                     "model": job["model"], "quality": job["quality"], "size": job["size"],
                     "refs": [Path(r).name for r in job["refs"]], "usage": usage, "usd": round(usd, 5),
                     "request_id": rid, "seconds": round(seconds, 1)})
                if not saved:
                    failed.append(job["sheet"])
                    print(f"  FAILED {job['sheet']}: the answer carried no picture", flush=True)
    finish(where)
    print(f"\n  made {made}, failed {len(failed)}, spent ${spent:.4f} (estimate ${total:.4f})")
    if unstarted:
        print("  not started: " + ", ".join(unstarted))
    if failed:
        print("  failed: " + ", ".join(failed))
    return 1 if failed or unstarted else 0


# ── batches ────────────────────────────────────────────────────────────────────────────
def batch_submit(jobs: list[dict], where: dict, args) -> int:
    per_ref, learnt = ref_tokens()
    total = print_plan(jobs, per_ref, learnt) * BATCH_FACTOR
    if not jobs:
        print("  nothing to make")
        return 0
    if total > args.max_usd:
        raise ToolError(f"the batch estimate, ${total:.2f}, is over --max-usd {args.max_usd:.2f}; raise it to go ahead")
    load_key()
    groups: dict[str, list[tuple[dict, str]]] = {}
    for job in jobs:
        endpoint, body = request_body(job)
        line = json.dumps({"custom_id": job["stems"][0], "method": "POST", "url": "/v1" + endpoint, "body": body})
        groups.setdefault("/v1" + endpoint, []).append((job, line))
    BATCHES.mkdir(parents=True, exist_ok=True)
    for endpoint, items in groups.items():
        chunk: list[tuple[dict, str]] = []
        size = 0
        for item in items + [None]:
            if item is not None and (not chunk or size + len(item[1]) + 1 <= BATCH_FILE_LIMIT):
                chunk.append(item)
                size += len(item[1]) + 1
                continue
            payload = ("\n".join(line for _, line in chunk) + "\n").encode("utf-8")
            upload = upload_file(payload, "requests.jsonl", "batch")
            batch, _ = request("POST", "/batches", json_body={
                "input_file_id": upload["id"], "endpoint": endpoint, "completion_window": "24h",
                "metadata": {"tool": "openai_image.py"}})
            record = {"batch_id": batch["id"], "endpoint": endpoint, "submitted": time.strftime("%Y-%m-%d %H:%M"),
                      "input_file_id": upload["id"], "where": where, "fetched": False,
                      "jobs": [dict(job, refs=[show_path(Path(r)) for r in job["refs"]]) for job, _ in chunk]}
            (BATCHES / (batch["id"] + ".json")).write_text(json.dumps(record, indent=1, ensure_ascii=False) + "\n",
                                                           encoding="utf-8")
            log({"mode": "batch", "status": "submitted", "batch_id": batch["id"], "endpoint": endpoint,
                 "sheets": [job["sheet"] for job, _ in chunk], "megabytes": round(len(payload) / 1e6, 1)})
            print(f"  submitted {batch['id']}: {len(chunk)} request{'s' if len(chunk) != 1 else ''} to {endpoint} "
                  f"({len(payload) / 1e6:.1f} MB), status {batch.get('status')}")
            if item is None:
                break
            chunk, size = [item], len(item[1]) + 1
    print("  back within 24 h: `batch status`, then `batch fetch BATCH_ID`")
    return 0


def batch_records() -> list[dict]:
    if not BATCHES.is_dir():
        return []
    return [json.loads(p.read_text(encoding="utf-8")) for p in sorted(BATCHES.glob("*.json"))]


def batch_status(batch_id: str | None) -> int:
    ids = [batch_id] if batch_id else [r["batch_id"] for r in batch_records() if not r.get("fetched")]
    if not ids:
        print("  no batch waiting (records: " + show_path(BATCHES) + ")")
        return 0
    for bid in ids:
        batch, _ = request("GET", "/batches/" + bid)
        counts = batch.get("request_counts") or {}
        print(f"  {bid}  {batch.get('status'):<11} {counts.get('completed', 0)}/{counts.get('total', 0)} done, "
              f"{counts.get('failed', 0)} failed  ({batch.get('endpoint')})")
    return 0


def jobs_from_input_file(batch: dict, args) -> list[dict]:
    """Rebuild the jobs from the batch's own input file when this checkout has no record of it."""
    blob, _ = request("GET", f"/files/{batch['input_file_id']}/content", raw=True, timeout=600.0)
    sheets = load_recipe(args.recipe) if args.recipe else {}
    jobs = []
    for line in blob.decode("utf-8").splitlines():
        if not line.strip():
            continue
        item = json.loads(line)
        body, stem = item["body"], item["custom_id"]
        sheet_id = stem
        while sheet_id not in sheets and "-" in sheet_id and sheets:
            sheet_id = sheet_id.rsplit("-", 1)[0]
        sheet = sheets.get(sheet_id, {})
        w, h = parse_size(body.get("size", "1024x1024"))
        n = int(body.get("n", 1))
        jobs.append({"sheet": sheet_id if sheet else stem, "stems": [stem] + [f"{stem}-{k}" for k in range(2, n + 1)],
                     "prompt": body.get("prompt", ""), "refs": ["(inline)"] * len(body.get("images") or []),
                     "input": sheet.get("input", ""), "size": [w, h], "model": body["model"],
                     "quality": body.get("quality", "auto"), "n": n, "kind": sheet.get("kind") or args.kind,
                     "what": sheet.get("what", ""), "kept": sheet.get("kept")})
    return jobs


def batch_fetch(batch_id: str, args) -> int:
    path = BATCHES / (batch_id + ".json")
    record = json.loads(path.read_text(encoding="utf-8")) if path.is_file() else None
    batch, _ = request("GET", "/batches/" + batch_id)
    status = batch.get("status")
    if status not in ("completed", "expired", "cancelled", "failed"):
        counts = batch.get("request_counts") or {}
        print(f"  {batch_id} is {status} ({counts.get('completed', 0)}/{counts.get('total', 0)} done); fetch it later")
        return 2
    if record:
        jobs, where = record["jobs"], record["where"]
    else:
        print("  no record of this batch here: rebuilding it from the batch's input file")
        jobs, where = jobs_from_input_file(batch, args), where_of(args)
    by_id = {job["stems"][0]: job for job in jobs}
    made, failed, spent = 0, [], 0.0
    if batch.get("output_file_id"):
        blob, _ = request("GET", f"/files/{batch['output_file_id']}/content", raw=True, timeout=600.0)
        for line in blob.decode("utf-8").splitlines():
            if not line.strip():
                continue
            item = json.loads(line)
            job = by_id.get(item.get("custom_id"))
            response = item.get("response") or {}
            if job is None:
                failed.append(f"{item.get('custom_id')} (not in the record)")
                continue
            if response.get("status_code") != 200:
                failed.append(job["sheet"])
                print(f"  FAILED {job['sheet']}: {json.dumps(response.get('body'))[:300]}")
                continue
            body = response.get("body") or {}
            usage = body.get("usage") or {}
            usd = cost_usd(job["model"], usage, batch=True)
            spent += usd
            pictures = body.get("data") or []
            saved = []
            for k, picture in enumerate(pictures[:len(job["stems"])]):
                stem = job["stems"][k]
                if already_made(stem) and not args.force:
                    print(f"  skip {stem}: already saved (--force to save it again)")
                    continue
                w, h = file_picture(base64.b64decode(picture["b64_json"]), job, stem, k, where,
                                    usd=usd / max(1, len(pictures)), request_id=response.get("request_id"), mode="batch")
                saved.append(stem)
                made += 1
                print(f"  saved {stem:<30} {w}x{h}  ${usd / max(1, len(pictures)):.4f}  ({describe_usage(usage)})")
            log({"mode": "batch", "status": "ok", "batch_id": batch_id, "sheet": job["sheet"], "stems": saved,
                 "model": job["model"], "quality": job["quality"], "size": job["size"],
                 "refs": [Path(r).name for r in job.get("refs", [])], "usage": usage, "usd": round(usd, 5),
                 "request_id": response.get("request_id")})
    for problem in ((batch.get("errors") or {}).get("data") or []):
        failed.append(str(problem.get("line") or problem.get("code")))
        print(f"  BATCH ERROR {problem.get('code')}: {problem.get('message')}")
    if batch.get("error_file_id"):
        blob, _ = request("GET", f"/files/{batch['error_file_id']}/content", raw=True, timeout=600.0)
        for line in blob.decode("utf-8").splitlines():
            if line.strip():
                item = json.loads(line)
                failed.append(str(item.get("custom_id")))
                print(f"  FAILED {item.get('custom_id')}: {json.dumps(item.get('error') or item.get('response'))[:300]}")
    finish(where)
    if record:
        record["fetched"] = True
        path.write_text(json.dumps(record, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"\n  {batch_id} ({status}): saved {made}, failed {len(failed)}, ${spent:.4f} at batch rates")
    return 1 if failed else 0


# ── other commands ─────────────────────────────────────────────────────────────────────
def file_local(args) -> int:
    """File pictures made somewhere else (the ChatGPT app, by hand from a web page) like ones made
    here: the original where `Tools/art_originals.py` says, a preview and a manifest row in the
    realm's home, the realm's page written again. Free: no key, no call, no line in the ledger.
    Each picture is ID=PATH, ID a sheet of the recipe (its prompt, inputs and `what` are recorded)."""
    from PIL import Image
    sheets = load_recipe(args.recipe)
    where = where_of(args)
    todo = []
    for pair in args.pictures:
        sheet_id, eq, path = pair.partition("=")
        if not eq or sheet_id not in sheets:
            raise ToolError(f"'{pair}': write ID=PATH with ID a sheet of {args.recipe}")
        file = Path(path).expanduser()
        if not file.is_file():
            raise ToolError(f"{path}: no such picture")
        with Image.open(file) as im:
            if im.format != "PNG":
                raise ToolError(f"{file.name} is {im.format}: originals are kept as PNG (convert it first)")
        if already_made(sheet_id) and not args.force:
            raise ToolError(f"{sheet_id} is already filed ({show_path(already_made(sheet_id))}); --force writes over it")
        todo.append((sheet_id, file))
    for sheet_id, file in todo:
        sheet = sheets[sheet_id]
        job = {"sheet": sheet_id, "prompt": sheet["prompt"], "model": "", "quality": "", "made_by": args.made_by,
               "source": args.source, "kind": sheet.get("kind") or args.kind, "what": sheet.get("what", ""),
               "input": ", ".join(as_list(sheet.get("input"))), "kept": sheet.get("kept")}
        w, h = file_picture(file.read_bytes(), job, sheet_id, 0, where, usd=0.0, request_id=None, mode="local")
        print(f"  filed {sheet_id:<30} {w}x{h}  from {file.name}")
    finish(where)
    return 0


def check() -> int:
    key, where = load_key()
    print(f"  key from {where if where == 'OPENAI_API_KEY' else show_path(Path(where))}")
    for model in MODELS.values():
        info, _ = request("GET", "/models/" + model)
        print(f"  {info.get('id', model)}: available")
    print("  (an unverified organisation only shows on the first paid call: a 403 that says so)")
    return 0


def key_check() -> int:
    """Is the key anywhere git would carry it? Compares bytes; prints file names only."""
    key = load_key()[0].encode("utf-8")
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
    print(f"  key check: {seen} files read, {len(hits)} contain the key"
          + (", and git's object store does" if in_history else ", git's object store clean"))
    for rel in hits:
        print("  KEY FOUND IN " + rel)
    return 1 if hits or in_history else 0


def add_generation_options(p: argparse.ArgumentParser, filing: bool = True) -> None:
    p.add_argument("--model", default=DEFAULT_MODEL, help="sunburst (default), flare, or a full model id")
    p.add_argument("--quality", default=DEFAULT_QUALITY, help="low, medium, high (default), xhigh, max, auto")
    p.add_argument("--aspect", help="16:9, 9:16, 1:1, 4:3, 3:4, 3:2, 2:3 (else the sheet's, else 1:1)")
    p.add_argument("--size", help="WIDTHxHEIGHT, multiples of 16 (overrides the aspect)")
    p.add_argument("--n", type=int, default=1, help="pictures per sheet (1-10; extra ones are ID-2, ID-3, ...)")
    p.add_argument("--take", help="a variant name: saved as ID-NAME beside the first")
    p.add_argument("--moderation", default="auto", choices=("auto", "low"))
    p.add_argument("--background", choices=("transparent", "opaque", "auto"))
    p.add_argument("--kind", default="components", help="a realm home's folder for sheets that name none")
    p.add_argument("--force", action="store_true", help="make a sheet again although its picture exists")
    p.add_argument("--max-usd", type=float, default=2.00, help="refuse a run estimated above this (default $2)")
    p.add_argument("--workers", type=int, default=3, help="calls at once (default 3)")
    if filing:
        p.add_argument("--realm", help="file in this realm's home, Docs/Art/Realms/<Realm>/ (e.g. VK)")
        p.add_argument("--set", help="file under Docs/Art/StyleExploration/<SET>/ (default: api)")


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(prog="openai_image.py", description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="cmd", required=True)
    sub.add_parser("check", help="does the key work, and are both GPT Image 2.5 models there? (free)")
    sub.add_parser("keycheck", help="is the key in any file git would carry?")
    for name, text in (("plan", "show what would be sent and its estimated cost (no key, no call)"),
                       ("run", "make the pictures now (paid)")):
        p = sub.add_parser(name, help=text)
        p.add_argument("recipe")
        p.add_argument("ids", nargs="*")
        p.add_argument("--all", action="store_true")
        add_generation_options(p)
    p = sub.add_parser("one", help="one picture from a prompt, no recipe (paid unless --plan)")
    p.add_argument("--id", required=True, help="the picture's id (its file name)")
    p.add_argument("--prompt")
    p.add_argument("--prompt-file")
    p.add_argument("--input", action="append", help="an input picture: a path or an image id (repeatable)")
    p.add_argument("--what", help="what the picture is, for a realm home's ledger")
    p.add_argument("--plan", action="store_true", help="only show what would be sent and its estimate")
    add_generation_options(p)
    p = sub.add_parser("file", help="file a picture made elsewhere like one made here (free)")
    p.add_argument("recipe")
    p.add_argument("pictures", nargs="+", metavar="ID=PATH")
    p.add_argument("--made-by", required=True, help="what painted it, as the manifest should name it")
    p.add_argument("--source", required=True, help="where and how it was made, for the manifest")
    p.add_argument("--realm")
    p.add_argument("--set")
    p.add_argument("--kind", default="components")
    p.add_argument("--force", action="store_true")
    p = sub.add_parser("batch", help="half price, back within 24 hours")
    bsub = p.add_subparsers(dest="bcmd", required=True)
    b = bsub.add_parser("submit")
    b.add_argument("recipe")
    b.add_argument("ids", nargs="*")
    b.add_argument("--all", action="store_true")
    add_generation_options(b)
    b = bsub.add_parser("status")
    b.add_argument("batch_id", nargs="?")
    b = bsub.add_parser("fetch")
    b.add_argument("batch_id")
    b.add_argument("--recipe", help="only when this checkout has no record of the batch")
    b.add_argument("--realm")
    b.add_argument("--set")
    b.add_argument("--kind", default="components")
    b.add_argument("--force", action="store_true")
    args = parser.parse_args(argv[1:])
    try:
        if args.cmd == "check":
            return check()
        if args.cmd == "keycheck":
            return key_check()
        if args.cmd == "file":
            return file_local(args)
        if args.cmd in ("plan", "run", "one") or (args.cmd == "batch" and args.bcmd == "submit"):
            if not 1 <= args.n <= 10:
                raise ToolError("--n is 1 to 10")
            where = where_of(args)
            jobs = one_job(args) if args.cmd == "one" else recipe_jobs(args)
            if args.cmd == "plan" or (args.cmd == "one" and args.plan):
                per_ref, learnt = ref_tokens()
                print_plan(jobs, per_ref, learnt)
                return 0
            if args.cmd == "batch":
                return batch_submit(jobs, where, args)
            return run_live(jobs, where, args)
        if args.cmd == "batch" and args.bcmd == "status":
            return batch_status(args.batch_id)
        if args.cmd == "batch" and args.bcmd == "fetch":
            return batch_fetch(args.batch_id, args)
    except ToolError as err:
        print("openai_image: " + str(err), file=sys.stderr)
        if isinstance(err, ApiError) and err.hint():
            print("  " + err.hint(), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
