# The art pipeline: Making pictures

Part of the `fableland-realm-art` skill: caveats moved word for word from `KNOWLEDGE.md` in v0.18.2, newest first. A new caveat goes at the top, under this line.

### "The same thing again, longer" wants the thing itself attached — a caveat (v0.22.6, the `yard` agent of the `game-start` session: the dais, the side bases, the root bed)

- **`fableland-realm-art` (generation): "the same thing again, longer" wants the thing itself attached.** The dais,
  its neighbour and the root bed each came right on the first roll with the settled picture attached FIRST and what
  it stands under second, and the prompt saying what differs in counts ("FOUR recesses instead of three"). $0.064 each.

### Growth clips between pinned stills: what Rika holds and what it does not — three caveats (v0.22.4, the `vines` agent of the `game-start` session: the bush, the briar, the great vine)

- **A plant wider than it is tall is set smaller in Rika's frame**, 8 px clear at each side, and the sidecar records
  the height it stands at (`rika.full_px`).
- **Words do not hold a height between two pinned pictures.** The briar's first clip overshot to 229 px against 138;
  a second take asked not to grow taller overshot to 230. Read by height; the next thing to try is a middle picture.
- **A growth read by height never shows the frames that settle back**, the young stage's own frame among them (all
  four plants, the vine included). A check that compares the young frame with the young still allows for the
  overshoot (a tenth of the height).

### A settled look is fed in as pictures, not as words — two caveats (v0.17.21, the `kh-art` session: the concepts painted a third time)

- **A style lock written in words is not a lock.** Symptom: the redo's concepts came back flat, pastel and soft, a
  storybook beside the thick dark gouache the owner had settled on ("这个两种艺术风格有点不搭边… 似乎并没有严肃执行"). The
  recipe's lock was kept word for word ("dark fairy-tale gouache… witch green…"), and the key picture was painted from
  those words alone (`"refs": []` in the ledger); everything else was painted from it. Rule: once a realm has a settled
  picture, every picture for it is painted with the settled pictures attached (a sheet's `input`), the first sheet of a
  recipe included; and words about composition never describe the paint ("flat shapes", "low contrast", "little detail"
  are handling words: say "few things" and "empty sky"). Why: a model reads "gouache" a hundred ways, and one phrase
  about quiet composition was read as flat paint. With the two settled pictures attached and the same composition, the
  look came back on the first roll, six times out of six.
- **What is painted from an anchor inherits its look.** Symptom: the vine's and the tree's stage sheets, painted from
  the flat key picture, were flat too, and so were the four Rika clips made from them and the stills in the game. Rule:
  when an anchor picture is replaced, list what was painted from it and repaint or re-approve each one: the manifest's
  `input` field is the chain (`grep '"input": "KHD-KH-REALM-A"' Docs/Art/Realms/KingdomOfHorror/manifest.json`). Why: a
  wrong anchor is not one wrong picture; here it was nine pictures, four clips and two obstacles' art.

### GPT Image 2.5 through OpenAI's API — five caveats (v0.15.1, the `openai-image` session, landed)
- **A key saved in `.secret/` is not ignored.**
  - *Symptom:* the owner saved the OpenAI key as `.secret/gpt-api`, and `git status` in the main
    checkout listed it as a new file. One `git add -A` there would have committed it.
  - *Rule:* keys go in `.secrets/` (plural) only, under the name the tool reads
    (`openai_api_key`, mode 600). Give the owner a one-line save command, and run
    `git check-ignore -v` on the file before anything reads it.
  - *Why:* both ignore rules (v0.12.22) name `.secrets/`, and one letter defeats them.
- **Name the quality.**
  - `quality: auto` may bill at `max`, about four times `high`. The tool defaults to `high`.
  - Layer separation wants `xhigh`: the cleanest cuts, for about $0.03 more.
  - Flare is twice as fast, but it pulled pieces of the wrong layer into all four layer edits:
    use Sunburst for cuts.
- **A POST that dropped mid-response may have been billed.**
  - Retry only what the server calls passing (429, 5xx). Never re-send an image POST after a
    lost connection.
  - Stop the whole run on 401, on 403 (an unverified organisation) and on
    `credit_balance_exhausted`.
- **Free sheets come back transparent.**
  - With no `background` set, the crab's sheet and the windmill's sheets came back RGBA with a
    clear ground, although the prompts ask for magenta or green. In-place edits stayed opaque.
  - `vk_objects.sheet()` takes that alpha as the cut-out. `aikit.load_rgb` converts to RGB and
    loses it: for an `aikit` cutter, pass `--background opaque` (not yet tried on a real call).
- **The estimate is exact for output and measured for input.**
  - Output tokens follow OpenAI's calculator formula (in the tool) to the token.
  - A 1792 × 1024 input picture is 1,479 tokens.
  - `Tools/openai_image/ledger.jsonl` keeps every call's usage.

### Tripo free sheets: "black with a halo" is a transparent PNG, and the pane's background tabs stall (v0.14.3, the `vk-art-kit` session, landed)
- **"Black with a halo" is not a failure (corrects the v0.13.2 caveats that re-rolled such sheets).**
  Symptom: free sheets looked black with glowing halos in Tripo's page and in JPG previews and were
  re-rolled six times here (earlier sessions marked `VKC-VK-CASTLE-TOWER`, `-CASTLE-NEAR`,
  `-CASTLE-NEAR-B`, `-TOWN-FORE`, `-WATERHOUSES` "no" for the same look). Rule: read the original's
  alpha before re-rolling — GPT Image 2.5 often returns RGBA with alpha 0 behind the pieces (the
  halo is colour left in clear pixels); `vk_objects.sheet` takes that alpha as the matte and
  `fetch_tripo_images.py` previews a transparent original on a checkerboard. Why: the page and a JPG
  drop the alpha.
- **A background tab of the built-in browser stalls page scripts:** timers throttle to once a
  minute and lazy lists never load, so a batch stalled half-submitted. Check
  `document.visibilityState`; if `hidden`, open the page in a new tab (it comes up visible) and
  close the stale one.
- **Tripo's page traps:** a promo dialog swallows the Generate click (close any `[role=dialog]`
  first); free sheets all start with the same key sentence, so harvest by a phrase unique to each;
  a run of submissions in one JS call outlives the tool's 45 s (start it detached, log to `window`);
  an aspect button toggles (click only when its `data-state` is not `on`); a history picture can
  come back as 2.4 KB of XML (fetch with `cache: 'no-store'` and check the size). The full list:
  `Docs/_handoff/vk-art-kit.md`.

### Tripo edits for the main page: what the generator had to learn (v0.13.3, mainpage, tooling)
- **Swap an input picture by closing the attached one first.** Click the attached thumbnail's
  close button (the `button` holding `.i-tripo:close`, class `right-1`), then set the new file,
  then check that exactly one `blob:` thumbnail of the right size is attached.
  `Tools/mainpage/carry.html` carries several input pictures and all the prompts in one
  `window.name` (the v0.12.29 caveat on `window.name`).
- **A wording can be refused.** An edit prompt that listed a chibi girl's "anatomy" (arms,
  legs, feet) failed and was refunded; the same fixes worded as "drawing mistakes" (hands,
  boot, gauntlet) went through — likely a content filter.
- **When GPT Image 2.5 fails an edit twice, change the route.** It could not clean the save
  book's pages (twice, refunded); Nano Banana Pro did it (its output is 1376 × 768). The
  background in colour failed twice as an edit and was made in code instead
  (`Tools/mainpage/build_round2.py --colour`, which keeps the grey picture's light and shade).
- **Touching figures on one sheet:** `build_layers.py` shrinks the mask until they separate,
  then grows each piece back.

### A free Tripo sheet asked for a glow, or of dark leaves or pale stilt houses, comes back on black with a halo — name chroma green first (v0.13.2, vk-kit, Tripo prompts)
- **Symptom:** free (not in-place) GPT Image 2.5 sheets asked for "the same soft painted glow"
  came back on black with glowing halos (the tower, the near leaves). Dark foliage was painted
  on black although magenta was asked for twice, and the pale water houses on stilts came back
  on black with a glow too (`VKC-VK-WATERHOUSES`). The town's foreground with the green key
  named last failed the same way (`VKC-VK-TOWN-FORE`).
- **Rule:** name chroma green (`#00FF00`) as the background first in the prompt, and leave the
  glow out. `vk_castle.green` keys it, and small green leaves in the subject survive.
  `VKC-VK-CASTLE-NEAR-C`, `VKC-VK-TOWN-FORE-B` and `VKC-VK-WATERHOUSES-B` each worked on the
  first try with green.
- **Why:** a halo on black cannot be keyed: the glow is painted into every edge of the subject.

### An open-ended Rika take drifts back to its start picture — cut it before the drift (v0.13.0, vk-foes, the crab's death and curl)
- **Symptom:** with no end picture, the death tipped the crab onto its back (frames 0-5) and
  then sat it up again facing the camera; the curl tucked it in and then let it peek out.
- **Rule:** an open-ended take is a source of frames, not a clip: pick the span that does the
  action (`"frames"` in the job, or `rika:<job>:a-b` in the foe's clip table). For a pose to
  end on, pin it with an end picture cut from the good frame of the first take (a re-roll).
- **Why:** the start picture is the strongest pull Rika has (RikaAnimation.md §5).

### Rika's API keeps nothing in the account's library (v0.13.0, vk-foes, reference)
- A job made through the API has `persist_images: false` and never shows on rika-ai.com; its
  sheet sits on `cdn.rika-ai.com` for as long as Rika keeps it. The repo is the only full
  copy: the raw sheet, the pictures sent and the job record in `<clip>/_rika/`, every call in
  `Tools/rika/ledger.jsonl`. The owner asked where they were, 2026-11-29.
- The tool's per-job "spent" counts a neighbour's charge when several are submitted in the
  same second; read the balance across the batch (8 a 256 px clip).

### A model grows what an old sheet carried by mistake — PumpKing's 36 px of teal came back as a cyan patch (v0.12.30, art tools)
- **Symptom:** his idle frame 0 carries the website's `#004040` ground in a gap between coat
  and arm (36 px). Rika took it for part of him and grew it into a bright cyan patch, up to
  345 px a frame.
- **Rule:** before sending a still, look for the website's teal in it. If a take grows it,
  measure that nothing of the character leans that way, then cut the family as ground
  (`post.cut_family` in the job: `{"colour": "#00FFFF", "excess": 40}`).
- **Why:** the model keeps the character's colours, mistakes included, and brightens them.

### `window.name` carries a local file into a page the pane will not let reach this Mac (v0.12.29, mugshots, tooling)
- **Symptom:** the browser pane has no file-upload tool; a page-side `fetch` from Tripo to
  `http://127.0.0.1:<port>` fails with `net::ERR_BLOCKED_BY_CLIENT`, an iframe is blocked the
  same way, and `window.open` returns null and navigates the tab itself.
- **Rule:** open a page of your own on `127.0.0.1`/`localhost` in the tab, let it put the
  file in `window.name` as a data URL (plus any long text, such as the prompt), then navigate
  that same tab to the site and read `window.name` there. 304 KB crossed intact.
- **Why:** `window.name` belongs to the tab, not the origin, and the pane does not clear it;
  it is also how a 2,700-character prompt gets typed without passing through the agent twice.

### An image-to-image entry on the Tripo page has a second button and a second picture (v0.12.29, mugshots, tooling)
- **Symptom:** the harvest reported the sheet as failed although it had finished.
- **Rule:** with an input image the entry's first button is the input's thumbnail and its
  first `img` is the input (`…/tripo-studio/…`); find the prompt among all the buttons and
  harvest only `…/generate-image/…` pictures (`mugshot_harvest.js`).

### A pop-up can cover the Tripo page between two checks (v0.12.29, mugshots, tooling)
- **Symptom:** a click on Generate Image landed on an "Exclusive Bonus" overlay that appeared
  after the page's state had been checked; nothing was submitted.
- **Rule:** look at a screenshot right before the click, close any pop-up (its ×, never its
  upgrade button), and confirm the submission by the newest entry's prompt and the counter
  dropping by 20.

### Rika's API returns the sheet on its ground colour — key it yourself, and choose the colour (v0.12.24, art tools)
- **Symptom:** Pixolotl's older Rika sheets carry dark-teal specks, and the white frames of
  `Pixo_dead` have a teal rim. The website paints `#004040` under a transparent sprite and
  removes it in the browser; the API does neither, and `#004040` is a colour she wears.
- **Rule:** send an opaque PNG at exactly `pixel_size`, the character on a colour measured
  to be far from every colour of hers (`#0000FF` for Pixolotl: 141 away), with a hard alpha
  edge. Key the result three ways: what the border reaches within a distance, the key
  colour's family where it touches removed ground, and enclosed holes. `sheet.py` does it;
  the numbers are in the job file.
- **Why:** the model shades its own ground (two blues came back, and darker smudges), and
  whatever it paints in the ground's colour must go with it.

### Pin a Rika clip's end with a picture; words do not hold a pose (v0.12.24, art tools)
- **Symptom:** `stun` take a, made from the idle still and a prompt, turned her to face the
  camera by frame 12 and made her cheerful.
- **Rule:** `use_end_image` with the start picture again, for a one-shot that returns to
  idle and for a loop (drop the last frame of a loop). For a clip in a pose or a mood she
  has no still of, start and end on a frame of an earlier Rika sheet, sent back exactly as
  it came (`"source": {"raw": …, "cell": [256, 256], "index": n}`).
- **Why:** the first frame matches the reference in 98 % of its pixels and, with an end
  picture, so does the last; without one the last frame is 13 % away and anything may have
  happened in between. A clip made from a generated frame is a little paler and small
  details slip (her eyes came out amber in `stun`).

### A Rika prompt names what the body does, in everyday words (v0.12.24, art tools)
- **Symptom:** "struck by an unseen blow coming from the right" was painted as a gust of
  wind. "One full slow backward somersault, rolling counter-clockwise" came back as a
  pirouette; "does one slow backflip on the spot" came back as the backflip.
- **Rule:** no noun that can be drawn (blow, wave, power, wheel); the action by its common
  name; the ending stated. "No effects" in the prompt is a request: sparkles were painted in
  two takes of eight, and `main_only` or `erase` in the job's `post` removes them.
- **Why:** the model illustrates nouns, and it knows actions by name, not by geometry.

### Draw a Rika character smaller than its frame (v0.12.24, art tools)
- **Symptom:** her older 256 px sheets draw her about 235 px tall, edge to edge, and the old
  run sheet is clipped at the frame even in a 384 px cell.
- **Rule:** the reference is the character at 192 px in the 256 px frame, centred; each
  clip's `.json` records the height, and a scene scales the clip by 235/192 to match her
  older sheets. Frame size and scale are data in the job file and the record.
- **Why:** her body never left the frame in eight takes, a full backflip included; on screen she is
  64 to 128 px tall, so the lost source pixels do not show.

### Small facts about the Rika service (v0.12.24, reference)
- V2 `/generate-v2` costs 8 credits when the long side is 256 px (6 below), V1 `/generate`
  5; the charge is taken at submit; packs are 40 / 250 / 1000 credits for $2.90 / $9.90 /
  $29.90. The site's docs page says 4 and 6, which is out of date.
- Three jobs at a time; a fourth is refused with HTTP 429 and costs nothing. A job takes
  160 to 300 s. Results are not kept: download at once.
- The sheet is RGB, six columns, frames at `pixel_size`, unused cells in a second ground
  tone. `output_params` is null and the expanded prompt is not returned.
- A `.gdignore` in `_rika/` keeps Godot from importing raw sheets, references and frames.

### API keys live in `.secrets/` of the main checkout — ignored twice, found from any worktree (v0.12.22, reference)
- **Rule:** a key file goes in `/Users/cyclops/fableland/.secrets/` (the folder 700, the file 600),
  never in a tracked path, a URL, a log or a chat message. `.secrets/` is in `.gitignore` **and** in
  the repository's `info/exclude`, which every worktree shares — the second is what covers a
  checkout whose branch predates the `.gitignore` line (`git check-ignore -v .secrets/x` shows which
  rule answers).
- **Finding it from a worktree:** an environment variable first (`RIKA_API_KEY`), then
  `<checkout>/.secrets/<name>`, then the main checkout's — `git rev-parse --path-format=absolute
  --git-common-dir` is `<main checkout>/.git`.
- **Why:** a worktree is a separate folder; an ignored file saved in one session's checkout does not
  exist in the next session's.

### Ask which style a character is drawn in before generating it — the first crab was painted in the map's medium (v0.12.17, art; the owner's correction)
- **Symptom:** the pilot's brief said "the style is decided" and named the beach's medium, and
  the crab's first sheet was generated in it — flat gouache, no outline. The owner ruled the
  same day that **characters keep one house style in every world, foes included**; the sheet
  was thrown away (20 credits) and the crab redrawn as chibi pixel art with an outline.
- **Rule:** two kinds of art, two styles. A *map* takes its realm's medium
  (`RealmStyleBible.md`); a *character* — fighter, foe, projectile, boss — takes the house
  style (`50-ART-AUDIO.md` §3; prompt block `house` in `Tools/foe_art/foe_prompts.json`) at
  the fighters' own scale (`Sprite2D.scale` 0.2819). Generate one test sheet of a new
  character and show it before making the rest.
- **Why:** it is also what makes the game readable — in a world painted without outlines, the
  outline is what says "actor" (`BeachTileSet.md` §5).

### The harvest need not carry the prompt, and the fetch script stamped every image "2026-11-25" (v0.12.16, tooling)
- **Symptom:** `fetch_tripo_images.py` wrote a hard-coded day into each manifest row, and the
  page-side harvest returned every prompt in full — 1,800 characters a sheet through the
  tool result, which is where an agent's context goes.
- **Rule:** the harvest sends `d` (the day read from the page) and `"p": "@recipe"`; the
  fetch script reads the prompt from a recipe file by id (`--recipe`). The harvest itself is
  now in the repository (`Tools/style_exploration/tripo_harvest.js`) — it had lived only in
  a transcript and had to be rediscovered from the page's DOM.
