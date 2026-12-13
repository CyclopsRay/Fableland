namespace Fableland.Menu.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Fableland.Run;
using Godot;

/// <summary>
/// Dev check and capture for the title page (Docs/MainPage.gdd §4): opens the real Menu scene,
/// points the mouse at each zone the way a player does (pushed input) and checks what answers —
/// the hovered zone, a protagonist answering for its realm over a chasm, the VOID king's smile,
/// the save book on zone 5, and on zone 6 with nothing to continue or a broken last save, nothing on
/// zones 1–4 — and that "the last run" is the slot written last.
///
///     Godot --headless --path . res://Scenes/Dev/MainPageCheck.tscn            # exit 0 = clean
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///         --resolution 1152x648 res://Scenes/Dev/MainPageCheck.tscn -- --out=/abs/dir
///
/// In a window, <c>--out</c> also saves the page at rest, with zone 5 hovered, with zone 6 hovered
/// (the spiral is the system cursor, which no capture holds, so it is painted into that picture
/// where the mouse is) and with the save slots open. Saves go to a scratch folder: the player's
/// own slots are never touched.
/// </summary>
public partial class MainPageCheck : Node
{
    // Points of the background (its pixels) that belong to one zone and no protagonist.
    private static readonly Vector2[] Probe =
    {
        Vector2.Zero,
        new(300f, 90f),     // 1 the Forgotten City
        new(1560f, 120f),   // 2 the Kingdom of Horror
        new(150f, 760f),    // 3 Starland
        new(1680f, 820f),   // 4 the Banboo Maze
        new(1150f, 900f),   // 5 the Vanilla Kingdom's harbour
        new(890f, 330f),    // 6 the typhoon
    };

    private readonly List<string> _failures = new();
    private string _outDir;
    private string _scratch;
    private Control _menu;
    private MainPage _page;

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--out=")) _outDir = arg["--out=".Length..];
        string savesBefore = SaveGameService.DirectoryOverride;
        _scratch = Path.Combine(Path.GetTempPath(), "fableland-mainpage-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(_scratch);
            SaveGameService.DirectoryOverride = _scratch;          // never the player's own slots
            if (Fableland.Debug.DebugManager.Instance is { } debug) debug.Visible = false;   // its DBG button is in every picture otherwise
            if (!string.IsNullOrEmpty(_outDir)) Directory.CreateDirectory(_outDir);
            CheckLastWrittenSlot();
            await Run();
        }
        catch (Exception e)
        {
            _failures.Add("the check threw: " + e);
        }
        finally
        {
            SaveGameService.DirectoryOverride = savesBefore;
            try { Directory.Delete(_scratch, true); } catch { /* a leftover temp folder is harmless */ }
        }
        foreach (string failure in _failures) GD.PrintErr("MainPageCheck: FAIL " + failure);
        GD.Print(_failures.Count == 0 ? "MainPageCheck: clean" : $"MainPageCheck: {_failures.Count} failure(s)");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private async Task Run()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _menu = ResourceLoader.Load<PackedScene>("res://Scenes/Menu.tscn").Instantiate<Control>();
        int practice = 0;
        // This check is the current scene: the Practice icon's scene change is counted, not made.
        ((MenuController)_menu).OpenPractice = () => practice++;
        AddChild(_menu);
        GD.Print($"MainPageCheck: the title page opened in {clock.ElapsedMilliseconds} ms (load, mipmaps, masks)");
        _page = _menu.GetNode<MainPage>("Page");
        var slots = _menu.GetNode<Control>("Center/SlotPanel");   // the old slot panel: no zone opens it now
        await Frames(3);

        // Where the mouse is decides the zone: each realm, the typhoon, and a protagonist over a
        // chasm answering for its own realm.
        for (int zone = 1; zone <= MainPage.Zones; zone++)
            Expect(_page.ZoneAt(Page(Probe[zone])) == zone, $"the probe of zone {zone} reads zone {_page.ZoneAt(Page(Probe[zone]))}");
        bool pictures = _page.GetNode<Sprite2D>("Stage/Fighter5").Texture.GetImage() != null;
        if (pictures)
        {
            // Pomegraknight's raised sword reaches into the abyss (zone 6's outline); Cleopastar's
            // cobra staff reaches over the chasm into zone 1's. Each answers for its own realm,
            // and the void just beyond each picture does not.
            Expect(_page.ZoneAt(Page(new Vector2(980f, 526f))) == 5, "Pomegraknight's sword over the abyss is not zone 5");
            Expect(_page.ZoneAt(Page(new Vector2(975f, 480f))) == MainPage.Typhoon, "the abyss above the sword is not the typhoon");
            Expect(_page.ZoneAt(Page(new Vector2(246f, 300f))) == 3, "Cleopastar's staff over zone 1 is not zone 3");
            Expect(_page.ZoneAt(Page(new Vector2(246f, 270f))) == 1, "zone 1 just above Cleopastar's staff is not zone 1");
        }
        else GD.Print("MainPageCheck: no pictures to read (headless) — the protagonists' own shapes are not checked");

        await Shoot("mainpage_rest");

        await Hover(Probe[5]);
        Expect(_page.HoveredZone == 5, $"pointing at zone 5 hovers zone {_page.HoveredZone}");
        await Shoot("mainpage_zone5");

        await Hover(Probe[MainPage.Typhoon]);
        Expect(_page.HoveredZone == MainPage.Typhoon, $"pointing at the typhoon hovers zone {_page.HoveredZone}");
        var smile = _page.GetNode<Sprite2D>("Stage/VoidKingSmile");
        Expect(smile.Modulate.A > 0.99f, $"the VOID king's smile shows at {smile.Modulate.A:0.00} on hover");
        await Shoot("mainpage_zone6", cursorAt: Page(Probe[MainPage.Typhoon]));

        // The Practice icon (the owner, 2026-12-13: "Yes, add it"): in the row after Map Creation, as the
        // sketch had Testing; a click on it opens practice, and nothing else does. What it opens is the
        // practice list, not the editor page (the owner, 2026-12-13: "instead of directly go to the editor
        // page, now first is a list of preset battles"); TestingCheck clicks the real icon and sees the list.
        var icons = _menu.GetNode<Control>("Chrome/Icons");
        Button practiceIcon = icons.GetNodeOrNull<Button>("PracticeButton");
        Expect(practiceIcon != null && practiceIcon.IsVisibleInTree() && practiceIcon.TooltipText == "Practice" && practiceIcon.Icon != null,
            "the title page has no Practice icon (in the icon row, named, with its picture)");
        if (practiceIcon != null)
        {
            Expect(practiceIcon.GetIndex() == icons.GetNode<Button>("MapCreationButton").GetIndex() + 1 && practiceIcon.GetIndex() < icons.GetNode<Button>("CreditsButton").GetIndex(),
                "the Practice icon is not between Map Creation and Credits");
            Rect2 rect = practiceIcon.GetGlobalRect();
            Expect(GetViewport().GetVisibleRect().Encloses(rect), $"the Practice icon is not wholly on the screen ({rect})");
            foreach (string other in new[] { "SettingsButton", "MapCreationButton", "CreditsButton", "TrophyButton", "DictionaryButton" })
                Expect(!rect.Intersects(icons.GetNode<Button>(other).GetGlobalRect()), $"the Practice icon overlaps {other}");
            Expect(practice == 0, "practice opened before its icon was clicked");
            await ClickScreen(rect.GetCenter());
            Expect(practice == 1, $"a click on the Practice icon opened practice {practice} time(s)");
            Expect(RunState.PracticeScenePath == "res://Scenes/Testing/PracticeList.tscn" && ResourceLoader.Exists(RunState.PracticeScenePath),
                "the practice list's scene is missing");
            Expect(RunState.TestingScenePath == "res://Scenes/Testing/TestingSetup.tscn" && ResourceLoader.Exists(RunState.TestingScenePath),
                "the practice editor page's scene is missing");
        }
        await Shoot("mainpage_practice");

        // Clicks. Zones 1–4: nothing. Zone 5: the save book over the page (v0.13.6).
        for (int zone = 1; zone <= 4; zone++)
        {
            await Click(Probe[zone]);
            Expect(!slots.Visible && OpenBook() == null, $"a click on zone {zone} opened the save slots or the save book");
        }
        await Click(Probe[5]);
        await Frames(2);
        Fableland.Menu.SaveBook book = OpenBook();
        Expect(book != null, "a click on Pomegraknight's realm did not open the save book");
        Expect(!slots.Visible, "Pomegraknight's realm opened the old save slots, not the save book");
        await Shoot("mainpage_savebook");
        book?.Close();
        await Frames(3);
        Expect(OpenBook() == null, "closing the save book left it on the title page");

        // Zone 6 with nothing to continue: the save book on its first page, where the quill starts
        // a new game (the owner, 2026-11-30: "Yes, the book").
        await Click(Probe[MainPage.Typhoon]);
        await Frames(2);
        book = OpenBook();
        Expect(book != null && book.Page == 0 && !slots.Visible,
            $"zone 6 with no save did not open the save book on its first page (book {book != null}, page {book?.Page})");
        book?.Close();
        await Frames(3);

        // Zone 6 when the last save is broken: the book, open on that save's smudged page.
        File.WriteAllText(Path.Combine(_scratch, "slot_2.json"), "{ this is not a save");
        await Click(Probe[MainPage.Typhoon]);
        await Frames(2);
        book = OpenBook();
        Expect(book != null && book.Page == 1 && book.Showing?.Kind == Fableland.Menu.BookPage.Kinds.Smudged && !slots.Visible,
            $"zone 6 with a broken last save did not open the book on its smudged page (page {book?.Page}, {book?.Showing?.Kind})");
        book?.Close();
        await Frames(3);
        Expect(OpenBook() == null, "closing the save book after zone 6 left it on the title page");
        File.Delete(Path.Combine(_scratch, "slot_2.json"));

        _menu.QueueFree();
        await Frames(2);
    }

    /// <summary>"The last run" is the slot written last, whatever its number; none is -1.</summary>
    private void CheckLastWrittenSlot()
    {
        Expect(SaveGameService.LastWrittenSlot() == -1, "an empty save folder has a last run");
        string first = Path.Combine(_scratch, "slot_1.json"), third = Path.Combine(_scratch, "slot_3.json");
        File.WriteAllText(first, "{}");
        File.WriteAllText(third, "{}");
        File.SetLastWriteTimeUtc(third, DateTime.UtcNow.AddMinutes(-5));
        Expect(SaveGameService.LastWrittenSlot() == 0, $"slot 1, written last, is not the last run ({SaveGameService.LastWrittenSlot()})");
        File.SetLastWriteTimeUtc(third, DateTime.UtcNow.AddMinutes(5));
        Expect(SaveGameService.LastWrittenSlot() == 2, $"slot 3, written last, is not the last run ({SaveGameService.LastWrittenSlot()})");
        File.Delete(first);
        File.Delete(third);
    }

    /// <summary>The save book lying on the title page, if one is open and not on its way out.</summary>
    private Fableland.Menu.SaveBook OpenBook()
    {
        foreach (Node child in _menu.GetChildren())
            if (child is Fableland.Menu.SaveBook book && !book.IsQueuedForDeletion()) return book;
        return null;
    }

    private Vector2 Page(Vector2 backgroundPixel) => _page.PagePoint(backgroundPixel);

    /// <summary>Hold the mouse on a point for a second (the fades take 0.4 s in, 0.6 s out). In
    /// a window the system's own cursor sends events too — or leaves the window — and takes the
    /// hover back, so the pushed one is pushed again every frame.</summary>
    private async Task Hover(Vector2 backgroundPixel)
    {
        Vector2 at = Page(backgroundPixel);
        ulong until = Time.GetTicksMsec() + 1000;
        while (Time.GetTicksMsec() < until)
        {
            GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
            await Frames(1);
        }
    }

    private Task Click(Vector2 backgroundPixel) => ClickScreen(Page(backgroundPixel));

    private async Task ClickScreen(Vector2 at)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await Frames(1);
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton
            {
                Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left,
                ButtonMask = pressed ? MouseButtonMask.Left : 0, Pressed = pressed,
            }, true);
        await Frames(2);
    }

    private async Task Shoot(string name, Vector2? cursorAt = null)
    {
        if (string.IsNullOrEmpty(_outDir) || DisplayServer.GetName() == "headless") return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        if (cursorAt is Vector2 at && _page.SpiralCursor?.GetImage() is Image spiral)
        {
            // The viewport may be drawn at a larger scale than its own size (a hi-dpi screen).
            // Its picture has no alpha: blending into it needs one, or the cursor is a square.
            float scale = image.GetWidth() / GetViewport().GetVisibleRect().Size.X;
            image.Convert(Image.Format.Rgba8);
            spiral.Convert(Image.Format.Rgba8);
            Vector2I size = new(Mathf.RoundToInt(spiral.GetWidth() * scale), Mathf.RoundToInt(spiral.GetHeight() * scale));
            spiral.Resize(size.X, size.Y, Image.Interpolation.Bilinear);
            image.BlendRect(spiral, new Rect2I(Vector2I.Zero, size), (Vector2I)(at * scale) - size / 2);
        }
        string file = Path.Combine(_outDir, name + ".png");
        Error error = image.SavePng(file);
        Expect(error == Error.Ok, $"could not write {file}: {error}");
        GD.Print($"MainPageCheck: wrote {file} ({image.GetWidth()}x{image.GetHeight()})");
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Expect(bool condition, string failure)
    {
        if (!condition) _failures.Add(failure);
    }
}
