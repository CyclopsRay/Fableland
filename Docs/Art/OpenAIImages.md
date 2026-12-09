# GPT Image 2.5 through OpenAI's API — the painter without Tripo

Tripo Studio's "GPT Image 2.5" is OpenAI's model. `Tools/openai_image/openai_image.py` calls it
directly. It reads the same recipe files as the Tripo route
(`Tools/realm_art/*_prompts.json`, `Tools/foe_art/foe_prompts.json`, …), attaches each sheet's
input picture from disk, and files the result exactly as `fetch_tripo_images.py` does, so
every cutting script downstream works unchanged. It was written on 2026-12-01, when Tripo was
down to 240 credits (12 pictures).

## 0. Why

| One picture | Cost |
|---|---|
| API, quality high: an edit of a 16:9 concept / a new 1:1 sheet | $0.051 / $0.055 (billed 2026-12-02) |
| API, quality xhigh: the same | $0.082 / $0.096 (billed 2026-12-02) |
| API, quality medium (estimate) | about $0.01–0.02 |
| API through the Batch API (back within 24 h) | half the above |
| Tripo, Pro plan credits ($20 for 3,000) | $0.13 (20 credits) |
| Tripo, $100 pack (12,000 credits) | $0.17 |
| Tripo, $10 top-up (1,000 credits) | $0.20 |

Prices come from OpenAI's pricing page and Tripo's pricing page, read on 2026-12-01. Beyond
the price, the API route also removes the Tripo page's failure points:
- No sign-in that expires and no sale pop-ups.
- No result links to harvest before they expire.
- Input pictures go straight from disk, with no `window.name` carry.
- The size is exact and the quality is chosen.
- The cost of every call is logged.

## 1. Setting up (the owner, once)

1. **Prepaid credit, not a subscription.** Sign in at platform.openai.com (the ChatGPT login
   works, but the API is billed separately and no ChatGPT plan below Pro pays for it).
   - Go to Settings → Billing → **Add payment details**, then buy credit: $5 minimum, $10
     default.
   - **Turn off "Use auto-reload"** before confirming, unless you want automatic purchases. It
     is on by default during setup.
   - Credits expire after a year and are not refundable.
   - To top up later: Billing → **Add to credit balance**. The new balance takes a few minutes
     to show.
   - The balance can dip slightly below zero; the overdraft comes off the next purchase. The
     tool's `--max-usd` is the real cap.

   (help.openai.com, "Setting up and managing prepaid API billing", read 2026-12-01.)
2. If OpenAI asks, verify the organisation (Settings → Organization → General → Verify, an
   ID check). OpenAI says GPT Image models may need it. Only the owner can do this.
3. Create an API key and copy it. Save it **without pasting it into a chat** (KNOWLEDGE
   v0.12.22): the first command makes the `.secrets` folder private, the second writes the
   copied key from the clipboard into a private file.

   ```bash
   mkdir -p /Users/cyclops/fableland/.secrets && chmod 700 /Users/cyclops/fableland/.secrets
   ```

   ```bash
   pbpaste > /Users/cyclops/fableland/.secrets/openai_api_key && chmod 600 /Users/cyclops/fableland/.secrets/openai_api_key
   ```

4. Check it. Both commands are free. `keycheck` confirms the key is in no file git would carry.

   ```bash
   /opt/homebrew/bin/python3 Tools/openai_image/openai_image.py check
   ```

   ```bash
   /opt/homebrew/bin/python3 Tools/openai_image/openai_image.py keycheck
   ```

The tool reads the key from `OPENAI_API_KEY` first, then from `.secrets/openai_api_key` in this
checkout, then from the main checkout's copy. It sends the key to api.openai.com and nowhere
else, and never prints or logs it.

## 2. Making pictures

```bash
PY=/opt/homebrew/bin/python3; T=Tools/openai_image/openai_image.py
$PY $T plan Tools/realm_art/vk_town_prompts.json --all --realm VK           # what would go, what it costs; no key, no call
$PY $T run  Tools/realm_art/vk_town_prompts.json VKC-VK-TOWN-SKY --realm VK # paid, now (a few seconds to a minute each)
$PY $T one  --id VKC-VK-TEST --prompt "…" --input VKC-VK-TOWN-A --aspect 16:9 --realm VK
$PY $T batch submit Tools/realm_art/vk_town_prompts.json --all --realm VK   # half price
$PY $T batch status
$PY $T batch fetch batch_…
```

- **Recipe fields used:**
  - `prompt` (expanded from `blocks`).
  - `aspect` (16:9 → 1792 × 1024, 1:1 → 1024², 3:4 → 1152 × 1536, the sizes Tripo returned)
    or an exact `size` such as `1920x1072`.
  - `input`: an image id that `Tools/art_originals.py` finds, a repository path, or a list of
    either (up to 16). A sheet with an input becomes an edit.
  - `kind`, `what`, `kept` (for the realm ledger).
  - `superseded`: `--all` skips such a sheet.
- **Filing:** `--realm VK` files a picture in the realm's home: the preview under `<kind>/`, a
  row in `manifest.json` (with `"usd"` and `"credits": 0`), and the pages rewritten (the
  ledger line adds the dollars). `--set NAME` files it under
  `Docs/Art/StyleExploration/NAME/` (default `api`). Full-size PNGs go where
  `art_originals.home()` says (`ArtOriginals/` in the main checkout).
- **Names:** a picture is named after its sheet id. `--n 3` makes `ID`, `ID-2` and `ID-3`;
  `--take b` makes `ID-b`. A sheet whose picture already exists is skipped (no charge) unless
  you pass `--force`.
- **Safety cap:** `--max-usd` (default $2) refuses a run whose estimate is higher, and stops
  starting new calls if the real spend gets there. `--workers 3` calls run at once.

## 3. Model and quality — the verdict (2026-12-02)

The first real run remade three sheets already made in Tripo:
- the town's far and middle layers, both edits of `VKC-VK-TOWN-A`;
- the crab's pose sheet `FOE-VK-CRAB`, text only.

It used both models, each at high and xhigh: 12 pictures, $0.83. The side-by-side pictures,
with Tripo's version and the input, are
`Docs/Art/StyleExploration/apicompare/compare-*.jpg`.

| Choice | What the run showed |
|---|---|
| `--model sunburst` (default) | `gpt-image-2.5-sunburst` matches Tripo's look: its crab sheet is the same crab, pose for pose, so it is most likely what Tripo runs. Its layer cuts keep the right things. |
| `--model flare` | `gpt-image-2.5-flare` is twice as fast (20–40 s) at the same price. In all four layer edits, though, it pulled in pieces of the wrong layer: a house roof in the far layer, the foreground houses and stalls in the middle one. Fine for text-only sheets and drafts; not for layer cuts. |
| `--quality high` (default) | As good as Tripo's for concept and pose sheets. In layer cuts it left a little extra, such as a band of sunset sky or a patch of sea. Never send `auto` in bulk: it may bill at `max`. |
| `--quality xhigh` | The cleanest layer cuts, the closest to Tripo's. Use it for layer separation, at about $0.03 more a picture. |
| Backgrounds | With no `--background`, every free sheet came back **transparent** (the crab, the windmill's tower and its sails), although the prompts ask for flat magenta or green. The in-place town edits stayed magenta. `vk_objects.py` (objects and buildings) uses a transparent sheet's own alpha as the cut-out, so it needs nothing. The `aikit` cutters (`build_foes.py` and the kits) drop the alpha (`aikit.load_rgb` converts to RGB). For those, pass `--background opaque`. That setting is not yet tried on a real call. |
| A building | The windmill's tower and sails, remade from `VKC-VK-HILL-A` at Sunburst high, cost $0.117 for both sheets. `vk_objects.py`'s `hill()` cut them unchanged: the same 11.2 × 20 m tower, the same colliders (the balcony one-way, the tower and cap solid, four soft sails) and the same sockets. Only one measure moved: the hub sits 14.3 m up, against Tripo's 14.9 m (the map was drawn for 15 m). See `apicompare/compare-windmill.jpg`. |
| Output cost at 1792 × 1024 | low $0.004 · medium $0.010 · high $0.037 · xhigh $0.068 · max $0.152. The run billed exactly the formula's token counts. |
| Newer and older models | GPT Image 2.6 is current at the same price. `gpt-image-2` is already deprecated, so 2.5 may be retired one day. The dated snapshots (`gpt-image-2.5-sunburst-2026-09-08`) pin the exact model if the look must not move. |

## 4. Costs and the ledger

- `plan` estimates the output tokens with the formula behind OpenAI's own calculator. It
  reproduces OpenAI's published table: 1792 × 1024 at high is 1,243 tokens ($0.037).
- The estimate also counts the prompt (a long one adds about $0.003) and each input picture.
  OpenAI publishes no formula for input pictures. Measured on 2026-12-02: a 1792 × 1024 input
  picture is 1,479 tokens ($0.012). The tool uses the average from
  `Tools/openai_image/ledger.jsonl`, or that measurement when the ledger is empty.
- Every call writes a line to the ledger: the sheet, model, quality, size and inputs, the
  `usage` OpenAI returned, the dollars and the request id. Each manifest row also carries its
  picture's dollars.

## 5. Batches (half price)

- `batch submit` sends one batch per endpoint, one for new pictures and one for edits. Input
  pictures travel inline, and a batch splits before 190 MB.
- The batch record goes to `Tools/openai_image/batches/<id>.json`. Commit the record if
  another session may do the fetch.
- Without the record, `batch fetch ID --recipe R --realm VK` rebuilds the jobs from the batch's
  own input file.
- OpenAI promises results within 24 hours, often sooner. Use batches for runs of many sheets
  that can wait overnight.

## 6. When a call fails

- **`moderation_blocked`:** the same filter Tripo hit. The tool doesn't retry it. Reword the
  prompt: on Tripo, "fix these drawing mistakes" passed where a list of "anatomy" fixes
  failed. `--moderation low` asks for less strict filtering.
- **429 and 5xx errors:** retried with backoff. A POST is **not** re-sent after a dropped
  connection, because it may have run and been billed.
- **401 (bad key), 403 (organisation not verified) or no credit left
  (`credit_balance_exhausted`):** the run stops at once without a retry and prints what the
  owner has to do.

## 7. What is proven and what is not

- **Proven on the real API (2026-12-02):**
  - `check`, then `run` for new pictures and for edits with an input picture: 12 calls, all
    succeeded, $0.8304 in all.
  - Every estimate was within a tenth of a cent of the bill.
  - Filing into a set worked.
  - The key moved from a folder git would carry into `.secrets/` (§1).
- **Offline only (2026-12-01):** retries, a blocked prompt, filing in a realm, and the batch
  round trip were tested on a stand-in for the API on this Mac (46 checks, plus 5 for an
  empty balance). The Batch API and `--background opaque` have not been called for real yet.

## 8. Pictures made in the ChatGPT app (the owner's subscription; v0.17.21)

The owner also has a ChatGPT subscription, and on 2026-12-09 asked for a repaint through it: "you should open chatgpt
instead of codex. I already opened it." A picture made there costs no API dollars. It is slower (one message at a time,
60 to 90 seconds a picture) and it takes the owner's screen while it runs, so it is for a handful of pictures the owner
asks for this way, not for a kit.

- **Where:** the ChatGPT desktop app (`/Applications/ChatGPT.app`, bundle id `com.openai.codex`), **Chat** mode. Work
  mode is Codex: an agent in a folder, not this. The Chat picker is a thinking-effort slider (it read Medium) with a
  model list behind its label: GPT-6.2, GPT-6, GPT-5.6. No model there is called Astra; the API has `gpt-6.2-astra`.
- **How:** computer use. Attach the pictures with `+` → Add photos & files (in the Open panel Cmd+Shift+G takes a typed
  folder: keep one folder per message, holding exactly the pictures to attach, and select all). Type the message as one
  paragraph: Return sends. Open the result, press the download arrow, name it; the Save sheet opens in the last folder
  used and does not take Cmd+Shift+G, so save there and move the file by the shell. Background clicks are refused while
  the app is frontmost or on another Space: the run needed the owner's yes to full-screen control, given back at the end.
- **What comes back:** a PNG, 1672 × 941 for "16:9" (the API gives 1792 × 1024).
- **Filing:** `openai_image.py file RECIPE ID=PICTURE.png … --realm KH --made-by "GPT-6.2 (ChatGPT app)" --source "…"`.
  The recipe's sheet holds the message as sent, the pictures attached (`input`) and what the picture is; the command
  writes the original, the preview and the manifest row like a call would, and the realm's page again. Free, no key, no
  line in the ledger. First use: `Tools/realm_art/khe_concept_prompts.json`, six pictures.
- **The `codex` command** on this Mac (npm, 0.128.0) is killed at start (exit 137). It was not used and is not needed.
