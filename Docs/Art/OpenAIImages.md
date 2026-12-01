# GPT Image 2.5 through OpenAI's API — the painter without Tripo

Tripo Studio's "GPT Image 2.5" is OpenAI's model. `Tools/openai_image/openai_image.py` calls it
directly. It reads the same recipe files as the Tripo route
(`Tools/realm_art/*_prompts.json`, `Tools/foe_art/foe_prompts.json`, …), attaches each sheet's
input picture from disk, and files the result exactly as `fetch_tripo_images.py` does, so
every cutting script downstream works unchanged. It was written on 2026-12-01, when Tripo was
down to 240 credits (12 pictures).

## 0. Why

| One 16:9 picture (1792 × 1024) | Cost |
|---|---|
| API, quality high | about $0.04, plus roughly a cent per attached input picture |
| API, quality medium | about $0.01–0.02 |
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

## 3. Model and quality

| Choice | What to know |
|---|---|
| `--model sunburst` (default) | `gpt-image-2.5-sunburst`, built "for workflows where editing precision matters most". Most of our sheets edit an attached picture. |
| `--model flare` | `gpt-image-2.5-flare`, built for speed. Same price per token. |
| Which one Tripo ran | Tripo says only "GPT Image 2.5". **The first real job compares both** on two or three sheets already made in Tripo (`--take sun`, `--take flare`). Record the verdict here. |
| `--quality high` (default) | Tripo's setting is unknown; compare high against xhigh on the same sheets. Never send `auto` in bulk: it may bill at `max`. |
| Output cost at 1792 × 1024 | low $0.004 · medium $0.010 · high $0.037 · xhigh $0.068 · max $0.152 |
| Newer and older models | GPT Image 2.6 is current at the same price. `gpt-image-2` is already deprecated, so 2.5 may be retired one day. The dated snapshots (`gpt-image-2.5-sunburst-2026-09-08`) pin the exact model if the look must not move. |

## 4. Costs and the ledger

- `plan` estimates the output tokens with the formula behind OpenAI's own calculator. It
  reproduces OpenAI's published table: 1792 × 1024 at high is 1,243 tokens ($0.037).
- The estimate also counts the prompt (a long one adds about $0.003) and each input picture.
  OpenAI publishes no formula for input pictures, so the tool guesses 1,500 tokens each until
  `Tools/openai_image/ledger.jsonl` holds a real edit. After that it uses the ledger's
  average.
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

- **Tested offline only (2026-12-01).** On a stand-in for the API on this Mac: plan, run,
  one, the cap, retries, a blocked prompt, filing in a realm and in a set, the batch round
  trip (with and without a record), check, keycheck and the host guards. All 46 checks pass.
  The request and response shapes follow OpenAI's API reference, but no real call has been
  made yet.
- **The first real run:** two or three sheets already made in Tripo, `plan` first, compared
  side by side with Tripo's pictures. That settles the model, the quality and the real cost
  of an input picture. Write the result into §3.
