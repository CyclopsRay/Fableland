# Hand-off: the save book, and the look of Endless darkness

Branch `claude/agitated-bell-645e4a` (from main v0.13.3 `1939533`), **unversioned**: the integrator
lands it on the owner's word, bumps the version trio and writes the shared docs (`KNOWLEDGE.md`,
`Migration.md`, `HANDOFF.md`, `CLAUDE.md`, `AGENTS.md`) from this note. Date: 2026-11-30.
Status: **built and checked; waiting for the owner's review of the pictures (§5).**

## 1. The owner's words

"Seems we don't need the delete-save branch anymore, if the new save method is implemented. Let's
implement the save book and the visual for endless darkness for now." The design is `Docs/MainPage.gdd`
§5b and §1 (briefs 8–14), which this build follows. The delete-save branch
`claude/eloquent-meitner-e0caf7` (`92f9985`) is **not** to be landed: its slot delete (`DeleteSlot`,
`SlotFiles`) is taken into this branch, its title-panel Delete button is not.

## 2. What is built

`Scenes/SaveBook.tscn` + `Scripts/Menu/SaveBook/` — the book (SB-A) as its own scene, laid out in the
art's own pixels (1376 × 768) and scaled to cover the screen.

- **Three pages, one per save slot**; the rust arrows at the pages' bottom corners (SB-A's own arrow,
  keyed off its paper) turn them and cycle, page 3 → page 1 and back; ← → keys too.
- **A written page** shows its save, written in ink that **bends with the page into the gutter**
  (the brief 10's "curved as the page roll": each page is a patch measured on the art, its top and
  bottom edges dipping at the gutter; the writing is drawn flat in a viewport and laid onto the page
  by a grid of triangles, crowding a little toward the gutter):
  - left: "Save N"; the fighters — **HP-band faces** (the HUD's rule: own face per band, else the old
    face tinted, else the generic mood face), **battle team first, then the bench** (the bench paler),
    the one in play ringed in gold; **the circle under each is its held item** (empty when none);
    **five fit the row's fixed window, shrinking past three**; "Day N" ("Day ???" in the VOID); wonder
    cores; stamina; "Began in *the world*" in the world's colour.
  - right: the run's **five worlds**, home first (the ones set foot in inked, the rest faint);
    **zone 6's variant** once the run has set foot in zone 6; **the backpack** (eight icons, "+N");
    the tally (places crossed, goals met, fighters and items found); **"A battle waits."** for a save
    made mid-fight.
  - **The SEED tag** on the ribbon shows the run's seed, written down the tag as SB-A had "SEED".
- **An empty page is blank** (only its folio, "— 2 —"). **An unreadable save is a smudged page**
  ("This page is smudged." and the loader's reason); it is never treated as empty.
- **Clicking a written page plays it** (load, then the map or the battle that waits). A finished run
  (won or lost) empties its page — the run already deletes its slot at `EndRun`; the book reads the
  slots from disk every time a page is shown.
- **The quill**: clicked, it leaves the post (its place shows the feather's dark shadow) and becomes
  the cursor, **standing** (`quill_cursor.png`, nib on the pointer). On an **empty page** it starts a
  new game; on a **written (or smudged) page** it asks first, in a small window: **"Want to
  overwrite?" / "The erased campaign will be marked as defeated."** — No (focused) keeps it; Yes goes
  on. **Clicking its place, Esc or a right click puts the quill back.**
- **A new game**: the **very first** (no new game ever started) begins at once in **the Vanilla
  Kingdom**; **every later one opens the thought bubble** — "A long, long time ago, there was a
  kingdom called……" over the six world pages (3 × 2, the concept's cloud). Clicking an open page
  picks it (it lifts) and **its name appears under the line in its colour with "?"**; the same page
  again, **or the name**, starts the game there. The campaign being written over is erased (and
  counted as a defeat) **only when the new game actually starts**, so putting the bubble away keeps it.
- **The unlock rule**: a world's page is open once **its realm's BOSS (the LV4 capital) has fallen in
  an earlier game**; **the Vanilla Kingdom always**; **DEBUG (the DBG switch) opens all**. A locked
  page is drained grey under a red wax seal; clicking it says why. **The Cloud Court stays sealed even
  under DEBUG**: it is not in the world pool yet (no `WorldDef`, no realm). Its colour is its silk's
  purple, lightened to read (the concept's (74, 70, 140)).
- **A game can now begin in another world**: `RunState.StartNewRunInSlot(slot, seed, homeAbbr, …)`
  builds the map around that home and starts with its protagonist (the Kingdom of Horror → PumpKing).
  The home is fed to the map generator with the seed, so it is **saved**: `RunSaveData.HomeWorld`
  (optional; absent = the Vanilla Kingdom, as every run until now — no save-version bump, like
  `Zone6` and `ItemLedger`). `HydrateSave` regenerates around it.
- **The seed tag with the quill**: after the **first win** (or under DEBUG), quill then tag lets the
  keyboard write a seed on it (letters and digits, upper case, eight at most; Backspace; Enter keeps
  it; Esc drops what was just typed). It stays on the tag in wet blue-black ink while the quill is in
  hand; the next new game grows from it. Before the first win the tag says so.
- **Endless darkness, the look only**: clicking **the lamp** puts the light out — the book crossfades
  to `SB-A-DARK` (everything dark, the soft light from the right) in 0.6 s, the ink on the pages dims
  and cools with the paper under it (a light map, dark ÷ lit, multiplies what is written), and the book
  shows **Endless darkness's one page** (blank, folio "— ∞ —", no arrows, no seed) instead of the
  three. The quill on it writes nothing ("its tale is not written yet"). Clicking the lamp again
  lights it. **No Endless mode, no Endless save** (the owner: not now).
- Esc closes the book when nothing is open; "Close the book" at its foot too.

**The record that outlives runs** — `Scripts/Run/GameProgress.cs`, `progress.json` beside
`settings.json` and the slots (it honours `SaveGameService.DirectoryOverride`, so checks never touch
the player's): `NewGamesStarted` (counted in `StartNewRunInSlot`, from the book and today's slot panel
alike), `Wins` / `Defeats` (counted in `EndRun` for runs on an overworld; an erased campaign counts as
a defeat), `BossesDefeated` (world abbreviations, recorded in `ReportGoal` the moment a realm's LV4
capital falls).

## 3. For the integrator

**The one line that opens the book from the new title page** (branch `claude/nervous-robinson-bcc8c3`,
`Scripts/Menu/MenuController.cs`, `OnZonePressed`): replace `ShowSaveSlots()` for Pomegraknight's zone

```csharp
else if (zone == PomegraknightZone) Fableland.Menu.SaveBook.Open(this);
```

The book lays itself over the page (a full-screen control that takes the mouse, so the page's zones
stop answering) and frees itself when closed (`SaveBook.Closed` fires first). Its zone 6
`ContinueLastRun` falls back to `ShowSaveSlots()` when there is nothing to continue — the same line
fits there. Once both are in, today's slot panel has no caller left.

**Until then, to try it:** DBG on → key 4 (the debug page) → **"Open the save book (from the title
screen)"** (it refuses anywhere else: playing a page would replace the run in progress); or F6 on
`Scenes/SaveBook.tscn`. Run as the current scene, the book closes back to the title.

**Files.** New: `Scenes/SaveBook.tscn`, `Scripts/Menu/SaveBook/{SaveBook,PageWriting,CurledPage,
WorldPicker,BookInk}.cs`, `Scripts/Run/GameProgress.cs`, the check `Scenes/Dev/SaveBookCheck.tscn` +
`Scripts/Menu/Dev/SaveBookCheck.cs`, the art `Assets/Sprites/UI/SaveBook/` (15 files, ~3.3 MB) and its
builder `Tools/mainpage/build_savebook.py` (from the full-size originals in `ArtOriginals/MainPage/`
and `Docs/Art/MainPage/layers/`; it cuts the quill off the post by one mask for both lights, keys
SB-A's arrow, draws the bubble, the seal and the dark light map). Changed:
- `Scripts/Run/SaveGameService.cs` — `DeleteSlot`, `SlotFiles`, `TemporaryPath` (from
  `92f9985`); `Delete` now wraps `DeleteSlot`; `RunSaveData.HomeWorld`.
- `Scripts/Run/RunState.cs` — `HomeWorld`; `StartNewRunInSlot(…, homeAbbr, …)` (the old overload
  starts in the Vanilla Kingdom); `NewRun(seed, homeAbbr = VK)`; the save/load of the home; the
  record's three hooks.
- `Scripts/Map/MapGenerator.cs` — `PickWorlds`, the five realms as `Generate` deals them, pulled out
  of `Generate` unchanged (one function: the page lists a save's worlds without building the map).
- `Scripts/Debug/DebugManager.cs` — the debug page's "Open the save book" button.

**Merging.** `git merge-tree --write-tree` of this branch (`8534a78`) with `claude/nervous-robinson-bcc8c3`
and with `claude/upbeat-mccarthy-4d93f9`: **both clean, no conflicts** (2026-11-30). Nothing here touches the title page's files (`Scenes/Menu.tscn`, `MenuController.cs`,
`MainPage.cs`). Shared files, in hunks of their own: `SaveGameService.cs` (the title-page branch adds
`LastWrittenSlot` after `GetSlotInfo`); `RunState.cs` and `DebugManager.cs` (the Testing branch
`claude/upbeat-mccarthy-4d93f9`: its `ClearSandbox()` goes in on the line after `NewRun`'s brace, whose
signature line this branch changed; the debug page's button sits after "Clear staged boss", away from
its TEST button). **When Testing lands:** a test fight must not feed the record — the hooks fire only
for a node found on the run's map (`ReportGoal`) and a run with an overworld (`EndRun`), which a
sandbox has neither of; confirm `IsSandbox` runs reach neither, or add `!IsSandbox` to both.

**KNOWLEDGE.md** — two entries, for the integrator to place:

- *A `PanelContainer` takes its size when it enters the tree: centring it from a `Resized` handler
  connected after `AddChild` never runs — put it in a `CenterContainer` (savebook, the overwrite
  question).* Symptom: the question showed in the top-left corner in the first window capture (the
  headless check passed). Rule: centre a dialog with a `CenterContainer` the size of its stage, and
  check its place in the check (`SaveBookCheck` asserts the panel's middle). Why: the container sizes
  its child as soon as it sorts it, before code after `AddChild` can listen.
- *What a world page starts is part of the save (savebook, designed in).* The run's home is fed to
  `MapGenerator.Generate` with the seed; a run begun in the Kingdom of Horror would wake up in the
  Vanilla Kingdom's map — every node id gone — if the home were not saved. Rule: v0.11.0's caveat
  again ("anything a seed is fed is part of the save"): `RunSaveData.HomeWorld`, absent = VK. An
  older build ignores the field and would rebuild such a save around the Vanilla Kingdom — do not
  play a non-VK save in a build from before this branch.

**Changelog line:** *"the save book (Docs/MainPage.gdd §5b): three save pages that cycle, written with
the curl of the page; the quill (new game, the overwrite question), the world bubble and the unlock
rule, games begun in any open world (the home saved), the seed tag; the lamp's Endless darkness, the
look only; `progress.json`, the record that outlives runs; the save-slot delete taken from the
delete-save branch."*

## 4. Checks (2026-11-30)

- `dotnet build Fableland.csproj` — 0 warnings, 0 errors.
- `Godot --headless --path . res://Scenes/Dev/SaveBookCheck.tscn` — **OK, 116 checks** (127 in a
  window with `--shots`, which adds the pictures; in a scratch save folder):
  shaders compile; a page's five worlds are the map's (three seeds × three homes); the delete takes
  only the slot's files; the written page (every line above), blank, smudged, the arrows cycling
  both ways; the quill taken and put back; the question (text, centred, No keeps it, Esc = No, Yes
  erases it as a defeat); the first game straight into the Vanilla Kingdom; later games through the
  bubble; the unlock rule through the run's own `ReportGoal` on the Kingdom of Horror's capital;
  DEBUG opening all but the Cloud Court; picking (name, colour, "?"), starting by the page again and
  by the name; a game from the Kingdom of Horror saved and loaded there (PumpKing, same node); the
  seed tag closed before the first win, then typed into the next game; a lost and a won run emptying
  their page and counted; the lamp out and back (Endless page, no arrows, the quill writes nothing);
  a written page played; Esc closing the book.
- `Godot --headless --path . res://Scenes/Run/RunWalkCheck.tscn` — **OK, 2134 checks, 8 worlds.**
- The player's own `user://saves` untouched (their files' times are from before this session) and
  no `progress.json` written there: every run of the checks went to scratch folders under a scratch
  `HOME`.
- Pictures: `-- --shots=<dir>` on the same check in a window (`open -g -n -W --env HOME=<scratch> -a
  /Applications/Godot_mono.app --args --path "$PWD" --resolution 1600x900
  res://Scenes/Dev/SaveBookCheck.tscn -- --shots=<dir>`), copies in `Docs/Art/MainPage/build/`:
  `savebook_lit`, `savebook_quill`, `savebook_overwrite`, `savebook_bubble`, `savebook_dark`.

## 5. For the owner to look at (the calls this build made where the GDD is silent)

1. The page arrows sit on the pages' bottom corners, as in SB-A (the sketch had them outside the book).
2. Each page carries a faint folio ("— 1 —"; Endless darkness's "— ∞ —"), so a blank page still says
   which it is.
3. The lamp works for everyone now (the look only); the GDD's gate — after a win with no protagonist
   dying — waits for the mode.
4. The seed tag also writes under DEBUG; the written seed stays on the tag in blue-black until a game
   uses it or the quill goes back.
5. The Cloud Court's page stays sealed under DEBUG (nothing to play there yet).
6. Zone 6's variant shows once the run has set foot in zone 6.
7. "Began in …" on the left page, now that a game can begin anywhere.

## 6. Notes

- A windowed run of the check once failed two quill steps that pass headless: a real mouse event
  reached the window (it opens on the visible desktop) mid-check. With `--shots` the check now turns
  the viewport's GUI input off and drives the book alone (`PointerArt` places the quill and the
  hovers); the rerun passed. Not a bug of the book; noted in case a capture looks odd.
- The pictures were sent to the owner (SendUserFile) on 2026-11-30.
- The Tripo budget was not touched: every new picture was cut or drawn in code from the concept's
  originals.
