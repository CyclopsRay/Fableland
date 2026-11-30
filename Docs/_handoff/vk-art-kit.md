# Hand-off — `vk-art-kit` (the Vanilla Kingdom's object art for the v0.14 map pool)

Branch `claude/vk-art-kit-aaf05d`, cut from the integrator's v0.14.1 (`fd89f20`). Commits are
unversioned; the integrator applies the version trio, `KNOWLEDGE.md`, `Migration.md`,
`HANDOFF.md` from this file. The task: the catalogue of `Docs/VanillaKingdomMaps.gdd` §4 (rows
*new* / *cut from …*) as keyed sprites at 64 px/m in `Assets/Objects/VanillaKingdom/<kind>.png`
with `<kind>.art.json` sidecars; backdrop layer sets for the new areas. The engine session
(`map-objects`) turns the sidecars into `.object.json` kinds.

## Where it stands

| Step (GDD §6 step 2) | State |
|---|---|
| 1. Beach kit (S1) | concept `VKC-VK-BEACH-A` made and sent — **waiting for the owner's review** |
| 2. Windmill (H1) | area concept `VKC-VK-HILL-A` made and sent with it — waiting |
| 3. Cottages, washing lines, stalls, fountain | not started (painted from `TOWN-A` / `CITY-A`) |
| 4. Orchard (L3) | area concept `VKC-VK-ORCHARD-A` made and sent — waiting |
| 5. City houses, colonnade, bell tower, terraces | not started (cut from `TOWN-B` / `CITY-A`) |
| 6. Harbour at near scale (S2) | not started |
| 7. Garden (B2) | area concept `VKC-VK-GARDEN-A` made and sent — waiting |

The four new areas' concepts were made in one batch so the owner reviews the look of every new
area at once; each is painted from the look-C concept nearest to it (inputs in the ledger), and all
four came back in the same hand as `TOWN-A` (pink sky, low sun on the right, gouache, cream and
coral). Prompts: `Tools/realm_art/vk_objects_prompts.json` (blocks copied word for word from
`vk_lookc_prompts.json`).

## Credit ledger (Tripo Studio web, GPT Image 2.5, 1 image, 20 credits each)

Counter 1080 at the start (2026-11-30 06:15 local).

| id | time | input | aspect | credits | kept |
|---|---|---|---|---|---|
| VKC-VK-BEACH-A | 06:16 | VKC-VK-TOWN-A | 16:9 | 20 | review |
| VKC-VK-HILL-A | 06:17 | VKC-VK-TOWN-B | 16:9 | 20 | review |
| VKC-VK-ORCHARD-A | 06:18 | VKC-VK-TOWN-B | 16:9 | 20 | review |
| VKC-VK-GARDEN-A | 06:18 | VKC-VK-CASTLE-A | 16:9 | 20 | review |

Session total: 4 images, 80 credits (counter 1080 → 1000). The owner allowed every download of
this session's Tripo pictures at once (2026-11-30).

## Caveats learnt (for `KNOWLEDGE.md`, symptom → rule → why)

- **Attaching an input picture twice.** Symptom: after `change` and `input` were both dispatched on
  the file input, the prompt box held two thumbnails of the same picture. Rule: dispatch `change`
  only, then poll until exactly one `blob:` thumbnail shows; to swap pictures click each
  thumbnail's close button (`div[class*="i-tripo:close"]`) first. Why: the uploader adds a picture
  on each event.
- **An aspect button toggles.** Symptom: clicking "16:9" when it was already on left every aspect
  off. Rule: click it only when its `data-state` is not `on`. Why: the buttons are toggles.
- **A history picture fetched once came back as 2.4 KB of XML.** Rule: fetch `img.src` with
  `cache: 'no-store'` and check the size (> 100 kB) before attaching. Why: not proven — likely a
  cached response for the thumbnail request.
- The page helpers used this session (attach, aspect, state, generate, harvest) are plain
  functions put on `window` from the JS tool; the pane closes when a turn ends, so they — and the
  four look-C input pictures (`window.__vkIn`) — are set up again in a new turn.

## Open questions for the owner

- Are the four concepts right (look, what is in them)? Nothing is cut before the answer.
