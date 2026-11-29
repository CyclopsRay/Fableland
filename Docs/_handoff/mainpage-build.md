# Hand-off: the main page, first playable build

Branch `claude/nervous-robinson-bcc8c3` (from main v0.13.3 `1939533`), **unversioned**: the
integrator lands it, bumps the version trio and writes the shared docs from this note.
Date: 2026-11-30. Design: `Docs/MainPage.gdd` (§2–§5; what is built is now its §6).

## 1. What was built

The game opens on the new title page: the continent seen from above, cut by the VOID into five
realms around the typhoon, the five protagonists over their lands. `Scenes/Menu.tscn` is still the
main scene; `MenuController` keeps its flows and the look is new.

| Where | What it does |
|---|---|
| Hover zone 1–5 | That realm crossfades to `bg_colour` through a soft mask made from its zone (in 0.4 s, out 0.6 s); its protagonist rises 10 px and floats ±7 px every 1.7 s. The picture itself never changes. |
| Hover zone 6 | The sharp, smiling VOID king fades in over the blurred one (55 % at rest); the cursor becomes a spiral. |
| Click zone 6 | Continues the save written last. With no save, the save slots open; a save that will not load opens them with the reason. |
| Click zone 5 | Today's save-slot panel, over the darkened page (the save book comes later). |
| Click zone 1–4 | Nothing (hover only). |
| Icons, bottom left | Settings → `SettingsDialog`; Map Creation (debug builds only) → the map browser; Credits, Trophy, Dictionary → a short note "X: not built yet". |
| Bottom right | Quit. |

Screenshots (sent to the owner): `Docs/Art/MainPage/build/mainpage_rest.jpg`,
`mainpage_zone5.jpg`, `mainpage_zone6.jpg` (the spiral is the system cursor, which no capture
holds: the check paints it in where the mouse is), `mainpage_slots.jpg` (zone 5 clicked).

## 2. Files

- `Scenes/Menu.tscn` — rebuilt. `Page` (`MainPage.cs`, clips) holds `Stage` — `Land` (`bg_rest`),
  `VoidKing` (blurred), `VoidKingSmile`, `Fighter1`…`Fighter5` (placed from `layout.json`),
  `Zone1`…`Zone6` (hidden `Polygon2D`s: the hit areas and the masks, in background pixels) — and
  `Shade`. `Chrome` holds `Icons` (`SettingsButton`, `MapCreationButton`, `CreditsButton`,
  `TrophyButton`, `DictionaryButton`), `Note` and `QuitButton`. **`Center/SlotPanel` and its
  children are unchanged, byte for byte**; `Center` is now `mouse_filter = IGNORE`, or its full
  screen would take every mouse event from the page.
- `Scripts/Menu/MainPage.cs` (new) — fits the stage over the page (cover), hit-tests a zone (a
  protagonist's own picture first, alpha ≥ 0.35, then the polygons), builds the masks at load
  (448 × 256, blurred), drives the land shader, the bob, the VOID king, the spiral cursor, and
  raises `ZonePressed`. It also raises `ui/hover` when the mouse enters a zone.
- `Scripts/Menu/MenuController.cs` — the page, the icons and Quit wired; `OnZonePressed` (6 →
  `ContinueLastRun`, 5 → `ShowSaveSlots`, `ui/press` for those two); `ShowNote`.
- `Scripts/Run/SaveGameService.cs` — `LastWrittenSlot()`: the slot file written last, -1 if none.
- `Scripts/Presentation/Audio/Dev/AudioCheck.cs` — pressed the old Play button
  (`Center/VBox/StartButton`); now `Chrome/Icons/CreditsButton`.
- `Scripts/Menu/Dev/MainPageCheck.cs` + `Scenes/Dev/MainPageCheck.tscn` (new) — the page check
  and capture (§4).
- `Assets/Sprites/UI/MainPage/` — the layers copied from `Docs/Art/MainPage/layers/` (`bg_rest`,
  `bg_colour`, the five `fighter_*`, `void_king_blur`, `void_king_smile`) and six line icons drawn
  here (`icon_settings|mapcreation|credits|trophy|dictionary|quit.svg`).
- `Docs/MainPage.gdd` — status line and §6.

Numbers that came from the concept tools: the VOID king's place (`build_round2.py`'s demo: eyes at
(896, 162), 430 px tall → scale 0.2638, the sharp layer at (761.7, 87.1), the blurred one, padded
40 px, at (751.1, 76.5)); each protagonist's scale is `layout.json`'s height over its picture's.

## 3. Decided here — to confirm with the owner

1. **Zone 6 with no save opens the save slots** (an empty slot starts a new game). The other
   reading: start a new game in the first empty slot at once.
2. **"The last run" is the slot file written last** (its file time); nothing new is stored.
3. **A broken last save** opens the slots with the reason; it does not fall back to an older save.
4. **The VOID king** follows the concept's hover demo: blurred at 55 % at rest, the sharp smiling
   layer on hover (the brief's "the blurred one at rest").
5. **The spiral cursor** is drawn in code (`MainPage.MakeSpiral`, 32 px): two dark arms with a gold
   rim and a dark eye. An all-dark spiral disappears on the storm. A drawn PNG can replace it.
6. **The zones** are drawn along the chasms (each chasm split at its middle). Pomegraknight's raised
   sword reaches into the abyss and Cleopastar's staff into zone 1. Each picture counts for its own
   realm.
7. **The icons** are placeholders drawn here (gear, map and pencil, star, trophy, book, power), with
   tooltips. The page has no title text, because the concept has none.
8. **The page covers the window**, cropping the edges. A 16:9 window loses 5 px top and bottom; a
   4:3 window cuts into the sides (Sifu Pangda's right edge).

## 4. Verification

- `dotnet build Fableland.csproj`: 0 warnings, 0 errors.
- Run check, `Godot --headless --path . res://Scenes/Run/RunWalkCheck.tscn`: **OK (2134 checks,
  8 worlds), exit 0**. It reaches the new page through Save & Quit.
- Audio check, `res://Scenes/Feedback/AudioCheck.tscn`: **OK (1108 checks), exit 0**. Its "99
  ObjectDB instances were leaked" warning lists only audio streams (`--verbose`); it does not come
  from the page.
- **The page check** (new), clean headless and in a window, three runs in a row:

  ```bash
  Godot --headless --path . res://Scenes/Dev/MainPageCheck.tscn      # exit 0 = clean
  open -g -n -W --env HOME=/scratch --stdout /scratch/shots.log -a /Applications/Godot_mono.app \
      --args --path "$PWD" --resolution 1152x648 res://Scenes/Dev/MainPageCheck.tscn -- --out=/abs/dir
  ```

  It checks a probe point in every zone; the sword and the staff answering for their realms, and the
  void just past them not; zone 5 and zone 6 hovered and the smile up; clicks on 1–4 doing nothing,
  zone 5 opening the slots with the page shaded and quiet, Back closing them; zone 6 with no save
  and with a broken save in slot 2; `LastWrittenSlot` by file time. Saves go to a temp folder. The
  page opens in about 0.2 s (load, mipmaps, masks). The two `ERROR: [SaveGame] Could not read save
  slot 2` lines are the broken save it writes on purpose.
- **Not seen yet:** the real spiral cursor on a real screen (a capture cannot hold it) and its size
  on a Retina screen (a 32 px image may show at 32 points). Moving the mouse over the typhoon once
  is enough to see it.

## 5. Landing it next to the delete-save branch

`claude/eloquent-meitner-e0caf7` (`92f9985`, waiting for the owner) changes the same slot panel.
This branch keeps `Center/SlotPanel` exactly as it was, puts its own `SaveGameService` method away
from that branch's hunks, and touches no `MenuController` line that branch changes.

**Trial merge (2026-11-30):** `git merge-tree --write-tree` of this branch and `92f9985` merges
with **no conflict** (`Menu.tscn`, `MenuController.cs`, `SaveGameService.cs`, `RunWalkCheck.cs`).
The merged scene holds the page and that branch's `Slot{N}Row/Slot{N}`, `Delete{N}` and
`ConfirmDelete`, and the merged C# **builds** (0 errors). The merged tree was not run. The page
check presses only `Center/SlotPanel/BackButton`, which both branches keep, so it should pass
there too. Run it after landing both.

## 6. For the integrator

- The version trio and a changelog line, e.g. *"the title page: the continent and its six zones,
  each realm taking its colour back on hover, the VOID king's smile and a spiral cursor over the
  typhoon; zone 6 continues the last run, zone 5 opens the save slots; the icon row and Quit"*.
- **KNOWLEDGE.md**, two caveats from this build (bugs fixed in the new check before it landed):
  1. *A viewport capture has no alpha — convert it before blending into it.* Symptom: the spiral
     painted into the zone-6 screenshot came out as a gold square. Rule: `Convert(Image.Format.Rgba8)`
     both the capture and the overlay before `BlendRect`. Why: `GetViewport().GetTexture().GetImage()`
     is RGB8; converting the overlay to the capture's format threw its alpha away.
  2. *A pushed mouse loses to the real one in a windowed check — push it every frame you wait.*
     Symptom: one windowed run of the page check failed "pointing at the typhoon hovers zone 0",
     the smile at 0.89 and fading: the system's cursor took the hover back during a one-second wait.
     Rule: hold a pushed pointer by pushing the same motion each frame (`MainPageCheck.Hover`).
     Headless has no real mouse, so only a windowed run shows it.
  - And a line under the v0.10.8 import-cache caveat: art added **after** `--import` is not imported
    either. A headless run then printed "No loader found for resource: …icon_settings.svg";
    run `--import` again.
- **`Docs/Instructions/40-QA.md`**: add the page check (the two commands above). Run it when the
  title page, `Menu.tscn` or the save-slot flow changes.
- `Docs/_handoff/mainpage.md` §6 "Next": the page scene is built.

## 7. Next (not in this build)

- The save book (§5b), replacing the slot panel that zone 5 opens.
- Zone 6's tornado spinning with its gold rim, and the protagonists' own hover clips (GDD §8.2–8.3).
- Keyboard and gamepad focus over the zones (the GDD §4 proposal).
- The owner's refined spiral cursor.
- Unrelated, seen in passing: the audio check leaks 99 audio-stream objects at exit (pre-existing).
