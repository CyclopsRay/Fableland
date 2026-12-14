namespace Fableland.Menu.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Fableland.Data;
using Fableland.Map;
using Fableland.MapCreation.Runtime;
using Fableland.Run;
using Godot;

/// <summary>
/// Headless check of the save book (Docs/MainPage.gdd §5b):
///
///     Godot --headless --path . res://Scenes/Dev/SaveBookCheck.tscn      # exit 0 = clean
///
/// In a scratch save folder (never the player's: <see cref="SaveGameService.DirectoryOverride"/>,
/// and the cross-game record with it), three pages from scratch saves — a written one with five
/// fighters, an empty one, a smudged one — and the arrows cycling them both ways; the quill taken
/// and put back (its place, Esc); the overwrite question (No keeps the save, Yes erases it as a
/// defeat); the very first new game starting in the Vanilla Kingdom at once and the next one
/// opening the world bubble; the unlock rule (a realm's boss beaten, through the run's own
/// ReportGoal; DEBUG opens all; the Cloud Court stays sealed); a game started in another world
/// regenerating around that home after a save and a load; the seed tag (closed before the first
/// win, then typed); a finished run emptying its page; the lamp's Endless darkness and back;
/// a written page played.
///
/// With <c>-- --shots=/abs/dir</c> in a window it also saves the book lit, dark, with the quill,
/// the overwrite question and the world bubble as PNGs.
/// </summary>
public partial class SaveBookCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;
    private string _shots;
    private bool _debug;
    private int _left;
    private string _scratch;

    public override void _Ready() => CallDeferred(MethodName.Begin);

    private async void Begin()
    {
        GetTree().CurrentScene = null;          // survive the run-over scene a finished run opens
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=", StringComparison.Ordinal)) _shots = arg["--shots=".Length..];

        _scratch = Path.Combine(Path.GetTempPath(), "fableland-savebook-" + Guid.NewGuid().ToString("N"));
        string savesBefore = SaveGameService.DirectoryOverride;
        try
        {
            Directory.CreateDirectory(_scratch);
            SaveGameService.DirectoryOverride = _scratch;     // never the player's slots or record
            CombatMapCatalog.UserMapsEnabled = false;
            GameProgress.Reload();
            Expect(GameProgress.FilePath.StartsWith(_scratch, StringComparison.Ordinal), "the record is not in the scratch folder: " + GameProgress.FilePath);
            if (Fableland.Debug.DebugManager.Instance != null) Fableland.Debug.DebugManager.Instance.Visible = _shots == null;
            // In a window the mouse is whoever's is on the desk: a click that lands on the book
            // mid-check would be the book's to answer. The check drives it alone.
            if (_shots != null) GetViewport().GuiDisableInput = true;

            CheckShaders();
            CheckWorldsAreTheMapsWorlds();
            CheckDeletingASlot();
            await CheckPages();
            await CheckQuillAndOverwrite();
            await CheckBubbleAndUnlocks();
            await CheckSeedTag();
            await CheckFinishedRunEmptiesItsPage();
            await CheckLamp();
            await CheckPlayingAPage();
            if (_shots != null) await Shoot();
        }
        catch (Exception e)
        {
            _problems.Add("the book check threw: " + e);
        }
        finally
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            SaveGameService.DirectoryOverride = savesBefore;
            CombatMapCatalog.UserMapsEnabled = true;
            GameProgress.Reload();
            try { if (Directory.Exists(_scratch)) Directory.Delete(_scratch, true); }
            catch { /* a leftover scratch folder in the temp directory is harmless */ }
        }

        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"SaveBookCheck: OK ({_checks} checks)"
            : $"SaveBookCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    // ---------------------------------------------------------------- set-up

    private SaveBook OpenBook()
    {
        SaveBook book = SaveBook.Open(this);
        book.DebugOn = () => _debug;
        book.LeaveForTheGame = () => _left++;
        book.MintSeed = () => "FRESH001";
        return book;
    }

    private static void CloseBook(SaveBook book)
    {
        if (IsInstanceValid(book)) book.Free();
    }

    /// <summary>A real run's save (the run's own writer), then dressed as a long run: five
    /// fighters (three in the team, the second in play), held items, a backpack, a mid-fight save.</summary>
    private RunSaveData WriteLongRun(int slot, string seed)
    {
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(slot, seed, out string error), $"slot {slot + 1}: the run could not start: {error}");
        Expect(SaveGameService.TryRead(slot, out RunSaveData save, out error), $"slot {slot + 1}: the new save could not be read: {error}");
        save.Day = 12;
        save.WonderCores = 35;
        save.Stamina = 3;
        save.Owned = new List<ProtagonistSaveData>
        {
            new() { Id = "Pomegraknight", HpRatio = 1f, HeldItemDefId = "fanchens_heart", HeldItemInstanceId = "i-1" },
            new() { Id = "Pixolotl", HpRatio = 0.6f },
            new() { Id = "Sifu Pangda", HpRatio = 0.15f, HeldItemDefId = "yukais_rope", HeldItemInstanceId = "i-2" },
            new() { Id = "PumpKing", HpRatio = 0.9f },
            new() { Id = "Cleopastar", HpRatio = 0.4f },
        };
        save.ActiveBuild = new List<string> { "Pixolotl", "Pomegraknight", "Sifu Pangda" };
        save.ActiveProtagonistIndex = 1;
        save.Items = new List<ItemSaveData>
        {
            new() { InstanceId = "i-3", DefId = "twisted_reality" },
            new() { InstanceId = "i-4", DefId = "forgotten_kashaya" },
        };
        save.NodesTraversed = 14;
        save.GoalsSucceeded = 6;
        save.ProtagonistsCollected = 5;
        save.ItemsCollected = 4;
        List<WorldDef> worlds = MapGenerator.PickWorlds(seed, "VK", WorldDef.Resolve(save.WorldPool));
        save.WorldsVisited = new List<string> { worlds[0].Abbr, worlds[2].Abbr };
        save.ResumeBattleNodeId = save.CurrentNodeId;
        save.Hearts = null;                   // an older build's: it named no hearts (NODES §2.2, 2026-12-14)
        Expect(SaveGameService.TryWrite(slot, save, out error), $"slot {slot + 1}: the dressed save could not be written: {error}");
        return save;
    }

    private static string SlotFile(int slot) => Path.Combine(SaveGameService.DirectoryOverride, $"slot_{slot + 1}.json");

    private void ResetRecord(int newGames = 0, int wins = 0, params string[] bosses)
    {
        string path = GameProgress.FilePath;
        if (File.Exists(path)) File.Delete(path);
        GameProgress.Reload();
        GameProgress progress = GameProgress.Current;
        progress.NewGamesStarted = newGames;
        progress.Wins = wins;
        progress.BossesDefeated = new List<string>(bosses);
        progress.Save();
    }

    private static T Find<T>(Node root, string name) where T : Node => root.FindChild(name, true, false) as T;

    private static List<string> Names(Node root)
    {
        var names = new List<string>();
        foreach (Node child in root.GetChildren()) names.Add(child.Name);
        return names;
    }

    // ---------------------------------------------------------------- 1. what draws

    private void CheckShaders()
    {
        Expect(BookInk.ShadersCompile(out string failed), $"shaders: the {failed} shader did not compile");
        GD.Print("  book     shaders        page light, ink circle, locked page compile");
    }

    /// <summary>The worlds a page lists are the ones the map deals: one function for both.</summary>
    private void CheckWorldsAreTheMapsWorlds()
    {
        foreach (string seed in new[] { "BOOK0001", "FABLELAND", "ZZZZ9" })
            foreach (string home in new[] { "VK", "KH", "TF" })
            {
                List<WorldDef> picked = MapGenerator.PickWorlds(seed, home, WorldDef.Pool);
                MapGraph graph = MapGenerator.Generate(seed, home, WorldDef.Pool);
                Expect(string.Join(",", picked.ConvertAll(w => w.Abbr)) == string.Join(",", graph.Worlds.ConvertAll(w => w.Abbr)) && picked[0].Abbr == home,
                    $"worlds: {seed} from {home} lists {string.Join(",", picked.ConvertAll(w => w.Abbr))}, the map deals {string.Join(",", graph.Worlds.ConvertAll(w => w.Abbr))}");
            }
        GD.Print("  book     worlds         a page's five worlds are the map's, home first, for three seeds from three homes");
    }

    /// <summary>What writing over a page deletes (the service's delete, from the delete-save
    /// branch): the slot's save and the temporary file a failed write leaves — not the other
    /// slots, the settings or the record beside them; an unreadable slot too; nothing out of range.</summary>
    private void CheckDeletingASlot()
    {
        static List<string> Files(string dir)
        {
            var names = new List<string>();
            foreach (string path in Directory.GetFiles(dir)) names.Add(Path.GetFileName(path));
            names.Sort(StringComparer.Ordinal);
            return names;
        }
        string folder = SaveGameService.DirectoryOverride;
        File.WriteAllText(Path.Combine(folder, "settings.json"), "{}");
        GameProgress.Current.Save();
        for (int slot = 0; slot < 2; slot++) SaveGameService.TryWrite(slot, new RunSaveData { Seed = "NEIGHBOUR" }, out _);
        Expect(SaveGameService.TryWrite(2, new RunSaveData { Seed = "DELETE3", Day = 2 }, out string error), "delete: slot 3 could not be written: " + error);
        File.WriteAllText(SlotFile(2) + ".tmp", "{}");
        List<string> before = Files(folder);
        Expect(SaveGameService.DeleteSlot(2, out error), "delete: slot 3 was not deleted: " + error);
        List<string> expected = before.FindAll(name => name != "slot_3.json" && name != "slot_3.json.tmp");
        Expect(string.Join(",", Files(folder)) == string.Join(",", expected), $"delete: deleting slot 3 left [{string.Join(", ", Files(folder))}], expected [{string.Join(", ", expected)}]");
        Expect(!SaveGameService.GetSlotInfo(2).Occupied && SaveGameService.DeleteSlot(2, out _), "delete: a deleted slot still reads as occupied, or deleting an empty one failed");
        Expect(!SaveGameService.DeleteSlot(SaveGameService.SlotCount, out error) && !string.IsNullOrEmpty(error), "delete: a slot out of range must be refused");
        File.WriteAllText(SlotFile(2), "not a save");
        Expect(SaveGameService.DeleteSlot(2, out _) && !File.Exists(SlotFile(2)), "delete: an unreadable slot was not deleted");
        foreach (int slot in new[] { 0, 1 }) SaveGameService.DeleteSlot(slot, out _);
        File.Delete(Path.Combine(folder, "settings.json"));
        GD.Print("  book     delete         a slot's save and its temporary file go; the other slots, settings.json and progress.json stay; an unreadable slot goes too");
    }

    // ---------------------------------------------------------------- 2. the pages

    private async Task CheckPages()
    {
        ResetRecord();
        RunSaveData longRun = WriteLongRun(0, "BOOK0001");
        File.WriteAllText(SlotFile(2), "not a save");
        SaveBook book = OpenBook();
        await Frames(2);
        try
        {
            // Page 1: written.
            Expect(book.Page == 0 && book.Showing.Kind == BookPage.Kinds.Written, $"pages: the book opened on page {book.Page + 1} ({book.Showing?.Kind})");
            Expect(Find<Label>(book.LeftWriting, "Heading")?.Text == "Save 1", "pages: page 1's heading is not 'Save 1'");
            Expect(Find<Label>(book.LeftWriting, "Day")?.Text == "Day 12", $"pages: page 1's day reads '{Find<Label>(book.LeftWriting, "Day")?.Text}'");
            Expect(Find<Label>(book.LeftWriting, "Cores")?.Text.Contains("35") == true && Find<Label>(book.LeftWriting, "Stamina")?.Text.Contains("3 / 5") == true,
                "pages: wonder cores or stamina missing");
            var fighters = Find<Control>(book.LeftWriting, "Fighters");
            List<string> faces = Names(fighters).FindAll(n => n.StartsWith("Face_", StringComparison.Ordinal));
            Expect(string.Join(",", faces) == "Face_Pixolotl,Face_Pomegraknight,Face_Sifu Pangda,Face_PumpKing,Face_Cleopastar",
                $"pages: the fighters are not team first, then the bench: {string.Join(",", faces)}");
            var first = Find<Control>(fighters, "Face_Pixolotl");
            float five = PageWriting.FaceSize(5);
            Expect(first != null && Mathf.IsEqualApprox(first.Size.X, five) && five < PageWriting.FullFace
                && 5 * five + 4 * PageWriting.RowGap <= PageWriting.RowWidth + 0.5f,
                $"pages: five faces are not shrunk to the row's window ({first?.Size.X} vs {five})");
            Expect(Find<Control>(fighters, "Held_Pomegraknight_fanchens_heart") != null && Find<Control>(fighters, "Held_Pixolotl_none") != null
                && Find<Control>(fighters, "Held_Sifu Pangda_yukais_rope") != null, "pages: a held item's circle is wrong");
            Expect(PageWriting.FaceSize(3) == PageWriting.FullFace && PageWriting.FaceSize(4) < PageWriting.FullFace, "pages: up to three faces should keep their full size");
            List<WorldDef> worlds = MapGenerator.PickWorlds(longRun.Seed, "VK", WorldDef.Resolve(longRun.WorldPool));
            var worldRows = Names(book.RightWriting).FindAll(n => n.StartsWith("World_", StringComparison.Ordinal));
            var expected = new List<string>();
            for (int i = 0; i < worlds.Count; i++) expected.Add($"World_{worlds[i].Abbr}_{(i == 0 || i == 2 ? "inked" : "faint")}");
            Expect(string.Join(",", worldRows) == string.Join(",", expected), $"pages: the worlds read {string.Join(",", worldRows)}, expected {string.Join(",", expected)}");
            Expect(Find<Control>(book.RightWriting, "Item_twisted_reality") != null && Find<Control>(book.RightWriting, "Item_forgotten_kashaya") != null,
                "pages: the backpack's items are missing");
            // The long run's save was made inside a fight by an older build: a page no longer says a
            // battle waits (every save opens on the map, v0.22), and says what its story is about.
            Expect(Find<Label>(book.RightWriting, "BattleWaits") == null && Find<Label>(book.RightWriting, "Story")?.Text == "A story about friendship.",
                $"pages: a page must say what its story is about, and never that a battle waits ('{Find<Label>(book.RightWriting, "Story")?.Text}')");
            Expect(Find<Label>(book.RightWriting, "TallyA")?.Text.Contains("14 places") == true, "pages: the tally is missing");
            Expect(Find<Control>(book.LeftWriting, "Began")?.GetChildCount() == 2, "pages: 'Began in …' is missing");
            Expect(book.TagText == "BOOK0001", $"pages: the tag reads '{book.TagText}', not the run's seed");

            // Page 2: empty — a blank page but for its folio. Page 3: smudged.
            book.TurnPage(+1);
            Expect(book.Page == 1 && book.Showing.Kind == BookPage.Kinds.Empty, $"pages: page 2 is {book.Showing.Kind}");
            Expect(Names(book.LeftWriting).Count == 1 && Find<Label>(book.LeftWriting, "Folio")?.Text == "— 2 —" && book.RightWriting.GetChildCount() == 0,
                $"pages: the empty page is not blank ({string.Join(",", Names(book.LeftWriting))} | {string.Join(",", Names(book.RightWriting))})");
            Expect(book.TagText == "", "pages: an empty page's tag is not blank");
            book.TurnPage(+1);
            Expect(book.Page == 2 && book.Showing.Kind == BookPage.Kinds.Smudged && Find<Label>(book.LeftWriting, "Smudged") != null && book.TagText == "?",
                $"pages: page 3 (unreadable) is {book.Showing.Kind}, tag '{book.TagText}'");
            Expect(File.ReadAllText(SlotFile(2)) == "not a save", "pages: reading a smudged page changed its file");
            book.TurnPage(+1);
            Expect(book.Page == 0, $"pages: the arrows do not cycle 3 → 1 (on page {book.Page + 1})");
            book.TurnPage(-1);
            Expect(book.Page == 2, $"pages: back from page 1 is not page 3 (page {book.Page + 1})");
            book.TurnPage(+1);
            Expect(book.ArrowsShown, "pages: the arrows are hidden in the light");
        }
        finally { CloseBook(book); }
        GD.Print("  book     pages          a written page (five fighters shrunk to the row, team first, held items, day, cores, stamina, worlds, backpack, tally, what its story is about, the seed on the tag); blank; smudged; the arrows cycle both ways");
    }

    // ---------------------------------------------------------------- 3. the quill

    private async Task CheckQuillAndOverwrite()
    {
        WriteLongRun(0, "BOOK0001");
        ResetRecord();                      // no new game started yet: the next is the very first
        SaveBook book = OpenBook();
        await Frames(2);
        try
        {
            book.ClickAt(SaveBook.QuillCentre);
            Expect(book.QuillInHand && book.QuillCursorRect.Visible, "quill: clicking it did not put it in the hand");
            book.ClickAt(SaveBook.QuillCentre);
            Expect(!book.QuillInHand && !book.QuillCursorRect.Visible, "quill: clicking its place did not put it back");
            book.ClickAt(SaveBook.QuillCentre);
            book.Escape();
            Expect(!book.QuillInHand && IsInstanceValid(book), "quill: Esc did not put it back (or closed the book)");

            // Over a written page it asks; No keeps the save and the quill.
            string before = File.ReadAllText(SlotFile(0));
            book.ClickAt(SaveBook.QuillCentre);
            book.ClickAt(SaveBook.LeftPageCentre);
            Expect(book.AskingOverwrite && book.OverwriteSlot == 0, "quill: a written page did not ask before writing over it");
            Label ask = Find<Label>(book, "Ask"), warn = Find<Label>(book, "Warning");
            Expect(ask?.Text == "Want to overwrite?" && warn?.Text == "The erased campaign will be marked as defeated.",
                $"quill: the question reads '{ask?.Text}' / '{warn?.Text}'");
            await Frames(2);
            var panel = Find<Control>(book, "Panel");
            Vector2 middle = panel == null ? Vector2.Zero : panel.Position + panel.Size / 2f;
            Expect(panel != null && panel.Size.X > 100f && middle.DistanceTo(SaveBook.ArtSize / 2f) < 2f,
                $"quill: the question is not in the middle of the book (its middle at {middle}, size {panel?.Size})");
            book.AnswerOverwrite(false);
            Expect(!book.AskingOverwrite && book.QuillInHand && File.ReadAllText(SlotFile(0)) == before && _left == 0,
                $"quill: No did not keep the save and the quill (asking {book.AskingOverwrite}, quill {book.QuillInHand}, file kept {File.ReadAllText(SlotFile(0)) == before}, left {_left})");
            book.ClickAt(SaveBook.LeftPageCentre);
            book.Escape();
            Expect(!book.AskingOverwrite && book.QuillInHand && File.ReadAllText(SlotFile(0)) == before, "quill: Esc on the question did not answer No");

            // Yes: the first new game ever — asked its story only, then straight into the Vanilla Kingdom.
            book.ClickAt(SaveBook.LeftPageCentre);
            book.AnswerOverwrite(true);
            Expect(book.PickingWorld && book.Picker.Step == WorldPicker.Steps.Story && File.ReadAllText(SlotFile(0)) == before,
                "quill: the very first new game did not ask what its story is about (or wrote over the page before it was answered)");
            book.Picker.ClickStory(StoryTable.Friendship);
            Expect(!book.PickingWorld, "quill: the very first new game asked for a kingdom");
            Expect(SaveGameService.TryRead(0, out RunSaveData fresh, out string error) && fresh.Seed == "FRESH001" && fresh.HomeWorld == "VK" && fresh.Day == 1,
                $"quill: the first new game was not written over page 1 in the Vanilla Kingdom ({error}; seed {fresh?.Seed}, home {fresh?.HomeWorld})");
            GameProgress progress = GameProgress.Current;
            Expect(progress.Defeats == 1 && progress.NewGamesStarted == 1, $"quill: the erased campaign was not marked as defeated, or the new game not counted ({progress.Defeats} defeats, {progress.NewGamesStarted} games)");
            Expect(_left == 1 && !book.QuillInHand, $"quill: the new game did not leave for the map with the quill put back (left {_left}, quill {book.QuillInHand})");
        }
        finally { CloseBook(book); }
        GD.Print("  book     quill          taken and put back (its place, Esc); over a written page: 'Want to overwrite? …' — No keeps it, Yes erases it as a defeat; the first new game is asked its story and starts in the Vanilla Kingdom");
    }

    // ---------------------------------------------------------------- 4. the bubble, the unlock rule

    private async Task CheckBubbleAndUnlocks()
    {
        ResetRecord(newGames: 1);
        foreach (int slot in new[] { 0, 1, 2 }) SaveGameService.DeleteSlot(slot, out _);
        SaveBook book = OpenBook();
        await Frames(2);
        _left = 0;
        try
        {
            book.ClickAt(SaveBook.QuillCentre);
            book.ClickAt(SaveBook.LeftPageCentre);
            Expect(!book.AskingOverwrite && book.PickingWorld && book.NewGameSlot == 0, "bubble: a later new game on an empty page did not open the world bubble");
            WorldPicker picker = book.Picker;
            picker.ClickStory(StoryTable.Friendship);   // the story first (v0.22); then the kingdoms
            Expect(picker.IsOpen("VK") && !picker.Sealed("VK"), "bubble: the Vanilla Kingdom's page is not always open");
            foreach (string world in new[] { "SL", "BM", "TF", "KH", "CC" })
                Expect(!picker.IsOpen(world) && picker.Sealed(world), $"bubble: {world}'s page is open with no boss beaten");
            picker.ClickPage("KH");
            Expect(picker.Picked == null && picker.NameShown == "", "bubble: a sealed page could be picked");
            picker.ClickPage("VK");
            Expect(picker.Picked == "VK" && picker.NameShown == "The Vanilla Kingdom?" && picker.NameColour.IsEqualApprox(WorldDef.ByAbbr("VK").Color),
                $"bubble: picking the Vanilla Kingdom shows '{picker.NameShown}' in {picker.NameColour}");
            book.Escape();
            Expect(!book.PickingWorld && book.QuillInHand && !File.Exists(SlotFile(0)), "bubble: Esc did not put the bubble away (and only the bubble)");

            // The rule, through the run's own report: beat the Kingdom of Horror's boss (its LV4
            // capital) in a run — and its page opens for the next game.
            RunState run = RunState.Instance;
            Expect(run.StartNewRunInSlot(2, "BOSSKH01", "KH", out string error), "unlock: a run from the Kingdom of Horror could not start: " + error);
            MapNode capital = run.Graph.Nodes.Find(n => n.Kind == NodeKind.Boss && n.Level == 4 && n.Zone == "KH");
            Expect(capital != null, "unlock: the run has no Kingdom of Horror capital");
            if (capital != null)
            {
                run.CurrentAdventure = new AdventureContext { NodeId = capital.Id, Kind = NodeKind.Boss, NodeLevel = 4 };
                run.ReportGoal(true, new RewardBundle());
                run.CurrentAdventure = null;
            }
            Expect(GameProgress.Current.HasBeatenBossOf("KH") && !GameProgress.Current.HasBeatenBossOf("SL"), "unlock: beating the realm's boss was not recorded (or recorded another)");
            SaveGameService.DeleteSlot(2, out _);
            book.Refresh();

            book.ClickAt(SaveBook.LeftPageCentre);
            picker.ClickStory(StoryTable.Friendship);
            Expect(book.PickingWorld && picker.IsOpen("KH") && !picker.Sealed("KH") && !picker.IsOpen("SL"), "unlock: the Kingdom of Horror's page did not open after its boss fell");
            picker.ClickPage("KH");
            Expect(picker.NameShown == "The Kingdom of Horror?", $"bubble: picking the Kingdom of Horror shows '{picker.NameShown}'");
            picker.ClickPage("KH");      // the same page again starts
            Expect(!book.PickingWorld && _left == 1, "bubble: the picked page clicked again did not start the game");
            Expect(SaveGameService.TryRead(0, out RunSaveData save, out error) && save.HomeWorld == "KH", $"bubble: page 1's new game did not begin in the Kingdom of Horror ({save?.HomeWorld}; {error})");

            // A game begun elsewhere wakes up there: the map regenerates around that home.
            string node = save?.CurrentNodeId;
            Expect(run.TryLoadRunFromSlot(0, out error) && run.HomeWorld == "KH" && run.Graph.Worlds[0].Abbr == "KH"
                && run.Owned.Count == 1 && run.Owned[0].Id == "PumpKing" && run.CurrentNodeId == node,
                $"home: a game begun in the Kingdom of Horror did not load there ({error}; home {run.HomeWorld}, first world {run.Graph?.Worlds[0].Abbr}, starter {(run.Owned.Count > 0 ? run.Owned[0].Id : "-")}, node {run.CurrentNodeId} vs {node})");

            // DEBUG opens every page — but the Cloud Court, not in the world pool yet.
            _debug = true;
            book.ClickAt(SaveBook.QuillCentre);
            book.TurnPage(+1);
            book.ClickAt(SaveBook.RightPageCentre);
            Expect(book.PickingWorld && book.NewGameSlot == 1, "debug: the bubble did not open on page 2");
            picker.ClickStory(StoryTable.Friendship);
            foreach (string world in new[] { "VK", "SL", "BM", "TF", "KH" })
                Expect(picker.IsOpen(world) && !picker.Sealed(world), $"debug: {world}'s page is sealed under DEBUG");
            Expect(!picker.IsOpen("CC") && picker.Sealed("CC"), "debug: the Cloud Court's page opened (it has no realm yet)");
            picker.ClickPage("SL");
            picker.ClickName();          // or the name starts
            Expect(!book.PickingWorld && SaveGameService.TryRead(1, out RunSaveData starland, out _) && starland.HomeWorld == "SL", "bubble: clicking the world's name did not start the game there");
            _debug = false;
        }
        finally { CloseBook(book); }
        GD.Print("  book     bubble         new games open it, on the story first; the Vanilla Kingdom always open, the rest sealed until their realm's boss falls (recorded by the run's own report), DEBUG opens all but the Cloud Court; picked: its name in its colour with '?', again or the name starts; a game from the Kingdom of Horror loads there");
    }

    // ---------------------------------------------------------------- 5. the seed tag

    private async Task CheckSeedTag()
    {
        ResetRecord(newGames: 3);
        foreach (int slot in new[] { 0, 1, 2 }) SaveGameService.DeleteSlot(slot, out _);
        SaveBook book = OpenBook();
        await Frames(2);
        _left = 0;
        try
        {
            book.ClickAt(SaveBook.QuillCentre);
            book.ClickAt(SaveBook.TagCentre);
            Expect(!book.TypingSeed && book.Note.Contains("Win a game"), $"seed: the tag took a seed before the first win (note '{book.Note}')");
            book.PutQuillBack();

            GameProgress.NoteRunEnded(won: true);
            book.ClickAt(SaveBook.TagCentre);
            Expect(!book.TypingSeed, "seed: the tag took a seed without the quill");
            book.ClickAt(SaveBook.QuillCentre);
            book.ClickAt(SaveBook.TagCentre);
            Expect(book.TypingSeed, "seed: after the first win, quill then tag did not start writing a seed");
            foreach (char c in "ab12-cd34xyz") book.TypeCharacter(c);
            Expect(book.PendingSeed == "AB12CD34", $"seed: typed '{book.PendingSeed}' (letters and digits, upper case, eight at most)");
            book.EraseCharacter();
            book.TypeCharacter('9');
            book.FinishTyping(keep: true);
            Expect(!book.TypingSeed && book.PendingSeed == "AB12CD39" && book.TagText == "AB12CD39" && book.TagInk.IsEqualApprox(BookInk.WetInk),
                $"seed: the tag shows '{book.TagText}' after Enter");
            book.ClickAt(SaveBook.TagCentre);
            book.TypeCharacter('Q');
            book.Escape();
            Expect(!book.TypingSeed && book.PendingSeed == "AB12CD39" && book.QuillInHand, $"seed: Esc while writing did not drop only the new writing ('{book.PendingSeed}')");

            book.ClickAt(SaveBook.LeftPageCentre);
            book.Picker.ClickStory(StoryTable.Friendship);
            book.Picker.ClickPage("VK");
            book.Picker.ClickPage("VK");
            Expect(SaveGameService.TryRead(0, out RunSaveData save, out string error) && save.Seed == "AB12CD39", $"seed: the new game did not grow from the written seed ({save?.Seed}; {error})");
            Expect(!book.QuillInHand && book.PendingSeed == "" && book.TagText == "AB12CD39" && book.TagInk.IsEqualApprox(BookInk.Ink),
                "seed: after the game started, the tag should show the page's own seed in ink");
            book.ClickAt(SaveBook.QuillCentre);
            book.ClickAt(SaveBook.TagCentre);
            book.TypeCharacter('Z');
            book.PutQuillBack();
            Expect(!book.TypingSeed && book.PendingSeed == "" && book.TagText == "AB12CD39", "seed: putting the quill back did not drop the seed being written");
        }
        finally { CloseBook(book); }
        GD.Print("  book     seed tag       closed before the first win; then quill, tag: letters and digits, eight at most, Backspace, Enter keeps it, Esc drops the new writing; the next new game grows from it");
    }

    // ---------------------------------------------------------------- 6. a finished run

    private async Task CheckFinishedRunEmptiesItsPage()
    {
        ResetRecord(newGames: 1);
        RunState run = RunState.Instance;
        foreach ((RunEndKind kind, bool won) in new[] { (RunEndKind.Death, false), (RunEndKind.Victory, true) })
        {
            int wins = GameProgress.Current.Wins, defeats = GameProgress.Current.Defeats;
            Expect(run.StartNewRunInSlot(1, "ENDED001", out string error) && File.Exists(SlotFile(1)), "finished: the run could not start: " + error);
            run.EndRun(kind);
            await Frames(3);
            Node over = GetTree().CurrentScene;
            if (over != null && over != this) { GetTree().CurrentScene = null; over.QueueFree(); }
            await Frames(1);
            Expect(!File.Exists(SlotFile(1)), $"finished: a run ended by {kind} kept its save");
            Expect(won ? GameProgress.Current.Wins == wins + 1 : GameProgress.Current.Defeats == defeats + 1, $"finished: the record did not count the {kind}");
            SaveBook book = OpenBook();
            await Frames(1);
            book.ShowPage(1);
            Expect(book.Showing.Kind == BookPage.Kinds.Empty, $"finished: the page of a run ended by {kind} is not empty");
            CloseBook(book);
        }
        GD.Print("  book     finished       a run ended (lost, won) empties its page, and the record counts it");
    }

    // ---------------------------------------------------------------- 7. the lamp

    private async Task CheckLamp()
    {
        ResetRecord(newGames: 2);
        WriteLongRun(0, "BOOK0001");
        SaveBook book = OpenBook();
        await Frames(2);
        _left = 0;
        try
        {
            book.ClickAt(SaveBook.LampCentre);
            Expect(book.Dark && book.Showing.Kind == BookPage.Kinds.Endless, "lamp: clicking it did not put the light out on Endless darkness's page");
            Expect(!book.ArrowsShown && book.TagText == "" && Find<Label>(book.LeftWriting, "Folio")?.Text == "— ∞ —" && book.RightWriting.GetChildCount() == 0,
                "lamp: Endless darkness's one page is not a blank page without arrows");
            for (int i = 0; i < 200 && book.Darkness < 1f; i++) await Frames(1);
            Expect(book.Darkness >= 1f, $"lamp: the light did not go all the way out ({book.Darkness:0.00})");
            book.TurnPage(+1);
            Expect(book.Showing.Kind == BookPage.Kinds.Endless, "lamp: the arrows turned the page in Endless darkness");
            book.ClickAt(SaveBook.QuillCentre);
            book.ClickAt(SaveBook.LeftPageCentre);
            Expect(!book.AskingOverwrite && !book.PickingWorld && _left == 0 && book.Note.Contains("Endless"), "lamp: the quill began something on Endless darkness's page");
            book.PutQuillBack();
            book.ClickAt(SaveBook.LampCentre);
            Expect(!book.Dark && book.Showing.Kind == BookPage.Kinds.Written && book.Page == 0, "lamp: clicking it again did not light the book on its page");
            for (int i = 0; i < 200 && book.Darkness > 0f; i++) await Frames(1);
            Expect(book.Darkness <= 0f, "lamp: the light did not come all the way back");
        }
        finally { CloseBook(book); }
        GD.Print("  book     lamp           out: Endless darkness's look and its one blank page (no arrows, no seed, the quill writes nothing); again: lit, the three pages back");
    }

    // ---------------------------------------------------------------- 8. playing a page; closing

    private async Task CheckPlayingAPage()
    {
        ResetRecord(newGames: 2);
        RunSaveData save = WriteLongRun(0, "PLAY0001");
        RunState run = RunState.Instance;
        // A run in memory on one heart (the same save, holding one): only the page's own save can give it three.
        RunSaveData oneHeart = SaveGameService.CloneRunSave(save, includeLastDayCheckpoint: true);
        oneHeart.Hearts = 1;
        Expect(SaveGameService.TryWrite(2, oneHeart, out string error) && run.TryLoadRunFromSlot(2, out error) && run.Hearts == 1,
            $"play: premise — a save holding one heart must load with one ({run.Hearts}; {error})");
        SaveGameService.DeleteSlot(2, out _);
        SaveBook book = OpenBook();
        await Frames(2);
        _left = 0;
        bool closed = false;
        book.Closed += () => closed = true;
        book.ClickAt(SaveBook.RightPageCentre);
        Expect(_left == 1 && run.Seed == "PLAY0001" && run.Day == 12 && run.ActiveSaveSlot == 0, $"play: clicking a written page did not load it (seed {run.Seed}, day {run.Day})");
        Expect(run.Hearts == run.HeartsAtStart && run.Hearts == 3, $"play: a page saved before hearts must play with its story's three ({run.Hearts})");
        book.ShowPage(1);
        book.ClickPage();
        Expect(_left == 1 && book.Note.Contains("quill"), "play: an empty page did something without the quill");
        book.Escape();
        await Frames(1);
        Expect(closed && !IsInstanceValid(book), "close: Esc with nothing open did not close the book");
        _ = save;
        GD.Print("  book     play           a written page plays its save (one from before hearts, with its story's three); Esc with nothing open closes the book");
    }

    // ---------------------------------------------------------------- the pictures (in a window)

    private async Task Shoot()
    {
        Directory.CreateDirectory(_shots);
        ResetRecord(newGames: 2, wins: 0, "KH");
        WriteLongRun(0, "BOOK0001");
        WriteLongRun(1, "QUILL002");
        SaveBook book = OpenBook();
        book.PointerArt = new Vector2(1100, 700);
        await Frames(30);
        await Save("savebook_lit");

        book.PointerArt = SaveBook.QuillCentre;
        await Frames(4);
        book.TakeQuill();
        book.TurnPage(+1);
        book.TurnPage(+1);           // page 3, empty
        book.PointerArt = new Vector2(905, 420);
        await Frames(20);
        await Save("savebook_quill");

        book.TurnPage(+1);           // page 1, written
        await Frames(10);
        book.ClickAt(SaveBook.LeftPageCentre);
        book.PointerArt = new Vector2(1012, 486);
        await Frames(10);
        await Save("savebook_overwrite");
        book.AnswerOverwrite(false);

        book.TurnPage(-1);           // page 3, empty
        book.ClickAt(SaveBook.RightPageCentre);
        book.PointerArt = new Vector2(690, 300);
        await Frames(12);
        await Save("savebook_story");
        book.Picker.ClickStory(StoryTable.Friendship);
        book.Picker.ClickPage("KH");
        book.PointerArt = new Vector2(820, 600);
        await Frames(12);
        await Save("savebook_bubble");
        book.Escape();
        book.PutQuillBack();

        book.TurnPage(+1);           // page 1
        book.ClickAt(SaveBook.LampCentre);
        book.PointerArt = new Vector2(1100, 700);
        await Frames(60);
        await Save("savebook_dark");
        CloseBook(book);
    }

    private async Task Save(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string path = Path.Combine(_shots, name + ".png");
        Expect(image != null && image.SavePng(path) == Error.Ok, "shots: could not save " + path);
        GD.Print("  shot     " + path);
    }
}
