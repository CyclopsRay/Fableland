# Hand-off — `openai-image` (GPT Image 2.5 through OpenAI's API, without Tripo)

**Branch:** `claude/tripo-credits-image-alternatives-1b8a85`, cut from `main` at `dc9274f`
(v0.15.0).

**Not landed.** Its commit is unversioned. The integrator applies the version trio (0.15.1 if
nothing lands first) and moves the text below into `KNOWLEDGE.md`, `Migration.md` and
`HANDOFF.md`.

**Untouched:** nothing was pushed. `main`, `LocalTimeScale`, the main checkout,
`ArtOriginals/` and the other worktrees were not written to. Every test wrote to a scratch
folder.

## The task

Tripo was down to 240 credits (12 pictures). The owner's requests, in order (2026-12-01):
1. "If I still want to use image 2.5 what is the cheapest, and more reliable, easiest way"
2. After the answer: "Yes, write it"
3. "How do I top up? Do I subscribe or recharge API?"
4. "Commit the working tree changes"

## What was found (read on developers.openai.com and tripo3d.ai, 2026-12-01)

- **The model:** Tripo's "GPT Image 2.5" is OpenAI's model, available on the API as
  `gpt-image-2.5-sunburst` (precise edits) and `gpt-image-2.5-flare` (speed). Tripo doesn't
  say which one it runs.
- **API price:** $8 per million image input tokens, $30 per million image output tokens, $5
  per million text input tokens. A 1792 × 1024 picture costs $0.037 at high quality (output
  only). The Batch API is half price.
- **Tripo price:** 20 credits a picture, which is $0.13 on Pro credits, $0.17 on the $100
  pack and $0.20 on a $10 top-up.
- **Resellers:** fal.ai and OpenRouter sell both models at OpenAI's rates.
- **ChatGPT plans:** they can't pin 2.5 and can't be scripted. The API is billed separately;
  only ChatGPT Pro includes API credit.
- **Billing:** prepaid credit ($5 minimum). Auto-reload is on by default during setup. A
  prepaid account that has run dry answers `credit_balance_exhausted`.

## What was added

- **`Tools/openai_image/openai_image.py`** (standard library + Pillow; Python 3.9 and 3.12):
  - **Commands:**
    - `plan` estimates the cost with no key and no call.
    - `run` makes pictures now (paid).
    - `one` makes one picture from a prompt, no recipe.
    - `batch submit|status|fetch` does the same at half price.
    - `check` confirms the key reaches both models (free).
    - `keycheck` confirms the key isn't in any file git would carry.
  - **Recipes and filing:** it reads the recipe files of `fetch_tripo_images.py` and files
    pictures the same way: originals through `art_originals.home()`, previews and manifest
    rows through `--realm` or `--set`. Rows carry `"usd"` and `"credits": 0`.
  - **Key:** read from `OPENAI_API_KEY`, else `.secrets/openai_api_key` (KNOWLEDGE v0.12.22).
    The key file only ever goes to api.openai.com. `OPENAI_IMAGE_BASE_URL` may point at a
    local test server only, which must get its key from the environment.
  - **Estimates:** the output-token formula of OpenAI's own calculator. Input pictures are
    guessed at 1,500 tokens each until the ledger (`Tools/openai_image/ledger.jsonl`) holds a
    real edit.
  - **Safety:** a cap (`--max-usd`, default $2). Retries on 429 and 5xx. A POST is never
    re-sent after a dropped connection (it may have been billed). The run stops at once on a
    bad key, an unverified organisation or an empty balance.
- **`Docs/Art/OpenAIImages.md`:** the manual — why, the owner's setup and top-up, commands,
  model and quality, costs, batches, failures, what is proven.
- **`Docs/Art/RealmRepaintPipeline.md`:** pointers in §3 and §10.5.
- **`Tools/style_exploration/realm_homes.py`:** a realm page's ledger line adds "and $X on
  OpenAI's API" when a row has `usd`. Every existing page regenerates byte-identical.

## Checks

- **Offline only.** On a stand-in for the API on this Mac: 46 checks across plan, run, one,
  the cap, a 429 retry, a blocked prompt, realm and set filing, the batch round trip (with
  and without its record), check, keycheck and the host guards, plus 5 checks for an empty
  balance. All pass.
- `py_compile` on `/usr/bin/python3` (3.9) and `/opt/homebrew/bin/python3` (3.12).
- `plan` on the real `vk_town_prompts.json` and `mugshot_prompts.json` resolves their inputs
  from `ArtOriginals/` and from repository paths.
- No C#, scene or map was touched, so the Godot checks were not needed.

## The first real run (2026-12-02)

- **The key:** the owner saved it as `.secret/gpt-api`, which git doesn't ignore. It was moved
  to `.secrets/openai_api_key` (mode 600). `check` passed, and `keycheck` found the key in no
  file git could commit.
- **The run:** 12 pictures, $0.8304, all succeeded. Three sheets already made in Tripo
  (`VKC-VK-TOWN-FAR` and `VKC-VK-TOWN-MIDDLE` as edits, `FOE-VK-CRAB` as a new sheet) were
  made with both models at high and xhigh. They are filed in
  `Docs/Art/StyleExploration/apicompare/`, with one side-by-side picture per sheet. The
  originals are in `ArtOriginals/`.
- **The verdict** (`OpenAIImages.md` §3):
  - Sunburst matches Tripo's look; Flare is twice as fast but pulls in other layers when
    cutting one.
  - xhigh gives the cleanest layer cuts.
  - Every estimate was within a tenth of a cent of the bill. An input picture is 1,479
    tokens.
- **A building:** on the owner's "Test a building creation, say the windmill", the windmill's
  tower and sails were remade from `VKC-VK-HILL-A` ($0.117).
  - `vk_objects.py`'s `hill()` cut them unchanged: the same size, colliders and sockets. The
    hub sits 14.3 m up, against Tripo's 14.9 m.
  - It was drawn beside Tripo's in `apicompare/compare-windmill.jpg`. Nothing under
    `Assets/` was written.
- **Open:** with no `background` set, free sheets come back transparent.
  - `vk_objects.py` takes the alpha as it is, so objects and buildings are fine.
  - The `aikit` cutters (foes, kits) drop the alpha, so pass `--background opaque` for those.
    That setting is not yet tried on a real call.

## For the integrator

- **KNOWLEDGE (reference):** through the Image API, `quality: auto` may bill at `max`, so
  always name the quality. A POST that drops mid-response may have run and been billed:
  never re-send it blindly.
- **HANDOFF §0:** the API route exists and waits on the owner's key.
