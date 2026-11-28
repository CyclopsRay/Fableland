# Hand-off — `rika-anim` (rika-ai.com tried on Pixolotl)

Branch `claude/rika-pixolotl-animation-ff90e0`, cut from v0.12.22 (`127f3b0`). Unversioned
commits; the integrator applies the version trio and moves the text below into
`KNOWLEDGE.md` / `Migration.md` / `HANDOFF.md`.

**Status: in progress.** This file is rewritten at each commit; the last commit's copy is
the truth.

## Where it stands (commit 1)

- `Tools/rika/rika.py` (the API client: key lookup, submit, poll, download, ledger, key
  scan) and `Tools/rika/sheet.py` (reference image in, keyed frames and sheet out, contact
  sheet and GIF) work end to end. Jobs are data: `Tools/rika/jobs/pixolotl.json`.
- **Made:** `hurt` (take b), 16 frames, 256 × 256, in
  `Assets/Sprites/Protagonists/Pixolotl/Pixo_hurt/`. Take a is kept in `_rika/` as a record
  (its prompt made the model paint a gust of wind).
- **Running when this was written:** `stun` (take a), `overcharge` (take a).
  **Not started:** `rewind`, `swim`. Their prompts are in the job file.
- **Credits:** 206 at the start; 8 per 256 px V2 call; 182 after `hurt` a, `hurt` b and
  `stun` a were submitted; `overcharge` a takes it to 174. Every call is a line in
  `Tools/rika/ledger.jsonl`.
- Not written yet: `Docs/Art/RikaAnimation.md`, the caveats, the changelog paragraph.

## To pick this up after a cut-off

```
/opt/homebrew/bin/python3 Tools/rika/rika.py credits
/opt/homebrew/bin/python3 Tools/rika/rika.py job <gen_id from ledger.jsonl>   # a job that was running
/opt/homebrew/bin/python3 Tools/rika/rika.py run pixolotl rewind --take a      # paid: 8 credits
/opt/homebrew/bin/python3 Tools/rika/sheet.py build pixolotl hurt              # raw sheet -> game sheet
/opt/homebrew/bin/python3 Tools/rika/sheet.py show pixolotl hurt               # contact sheet + GIF
/opt/homebrew/bin/python3 Tools/rika/rika.py keycheck                          # exit 0 = the key is in no file git carries
```

A job that finished on Rika's side while nobody was polling can still be fetched for a
while with `rika.py job <gen_id>` (the `output_images` URL); the service does not keep API
results for long.
