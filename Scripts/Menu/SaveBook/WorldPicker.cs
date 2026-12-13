using System;
using System.Collections.Generic;
using Fableland.Data;
using Godot;

namespace Fableland.Menu;

/// <summary>
/// The new game's thought bubble (Docs/MainPage.gdd §5b–§5c), in two steps.
///
/// <para><b>The story</b> (the owner, 2026-12-13): "This is a story about ……" over the stories, gentlest
/// first — a run's difficulty (<see cref="StoryTable"/>). Each is its word, a line of its own and what its
/// ship gives, written from its numeric file. Clicking one picks it and goes on.</para>
///
/// <para><b>The kingdom</b> (the owner's briefs 11–12): "A long, long time ago, there was a kingdom
/// called……" over six little world pages, 3 × 2, each on its own civilisation's paper. Clicking an open
/// page picks it — it lifts, and the world's name appears under the line in its colour with a question
/// mark; the same page again, or the name, starts the game there. A locked page is drained and sealed:
/// its realm's BOSS has not been beaten in an earlier game (DEBUG opens every one). The Cloud Court is
/// not in the world pool yet, so its page stays sealed. The story picked stands over the line, and an
/// arrow at the bottom left goes back to change it.</para>
///
/// A game with one kingdom to start in (the very first) asks the story only. Laid out in the book's
/// pixels; a child of the book's stage.
/// </summary>
public partial class WorldPicker : Control
{
    /// <summary>The pages in the bubble's order: top row, then bottom row.</summary>
    public static readonly string[] Worlds = { "VK", "SL", "BM", "TF", "KH", "CC" };

    /// <summary>What the bubble is asking.</summary>
    public enum Steps { Story, World }

    private static readonly float[] Columns = { 327f, 688f, 1049f };
    private static readonly float[] RowsY = { 330f, 586f };
    private static readonly Vector2 PageBox = new(322f, 240f);
    private const float PickedLift = 1.10f;
    private const float HoverLift = 1.04f;

    // The stories' rows, in the book's pixels: one under another, under the line.
    private const float StoryTop = 150f, StoryRow = 104f, StoryWidth = 880f;
    /// <summary>Where the arrow back to the stories sits: bottom left, beside the lower row of pages.</summary>
    public static readonly Vector2 BackArrowAt = new(100f, 606f);

    /// <summary>The player picked a world twice (or its name): start the game there.</summary>
    public event Action<string> Chosen;
    /// <summary>The bubble was put away without a choice (a click outside it).</summary>
    public event Action Dismissed;

    /// <summary>The world picked so far, or null.</summary>
    public string Picked { get; private set; }
    /// <summary>The story picked (its id), or null while the bubble still asks for it.</summary>
    public string Story { get; private set; }
    public Steps Step { get; private set; } = Steps.Story;

    private Func<string, bool> _isOpen = _ => true;
    private string _onlyWorld;
    private readonly TextureRect[] _pages = new TextureRect[6];
    private readonly TextureRect[] _shadows = new TextureRect[6];
    private readonly TextureRect[] _seals = new TextureRect[6];
    private readonly Vector2[] _rest = new Vector2[6];
    private readonly List<CanvasItem> _worldStep = new();
    private readonly List<CanvasItem> _storyStep = new();
    private readonly Dictionary<string, Control> _storyRows = new();
    private readonly Dictionary<string, Label> _storyWords = new();
    private readonly Dictionary<string, Label> _storyLines = new();
    private readonly Dictionary<string, Label> _storyShips = new();
    private Label _name;
    private Label _hint;
    private Label _told;
    private TextureButton _back;
    private int _hovered = -1;
    private string _hoveredStory;
    private float _hintSeconds;

    public static Texture2D PageTexture(string abbr) => GD.Load<Texture2D>($"res://Assets/Sprites/UI/SaveBook/page_{abbr}.png");

    /// <summary>A story's ink: warm for the gentlest, darkening as the telling does.</summary>
    public static Color StoryInk(string id) => id switch
    {
        StoryTable.Friendship => new Color(0.74f, 0.30f, 0.38f),
        StoryTable.Adventure => new Color(0.13f, 0.46f, 0.42f),
        StoryTable.Tribulation => new Color(0.64f, 0.39f, 0.08f),
        StoryTable.Catastrophe => new Color(0.60f, 0.12f, 0.10f),
        StoryTable.Annihilation => new Color(0.17f, 0.10f, 0.22f),
        _ => new Color(0.20f, 0.17f, 0.24f),
    };

    public void Build(Texture2D bubble, Texture2D seal, Texture2D arrow = null)
    {
        Size = SaveBook.ArtSize;
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(new ColorRect { Name = "Dim", Color = new Color(0.02f, 0.02f, 0.04f, 0.55f), Size = SaveBook.ArtSize, MouseFilter = MouseFilterEnum.Ignore });
        AddChild(new TextureRect { Name = "Bubble", Texture = bubble, Size = SaveBook.ArtSize, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore });

        BuildStories();
        BuildWorlds(seal, arrow);

        _hint = BookInk.Write("", BookInk.Italic, 24, new Color(0.28f, 0.22f, 0.26f), HorizontalAlignment.Center);
        _hint.Name = "Hint";
        _hint.Position = new Vector2(0, 716);
        _hint.Size = new Vector2(SaveBook.ArtSize.X, 34);
        AddChild(_hint);
        Visible = false;
    }

    // ================================================================ the story

    private void BuildStories()
    {
        var line = BookInk.Write("This is a story about ……", BookInk.Italic, 36, new Color(0.20f, 0.17f, 0.24f), HorizontalAlignment.Center);
        line.Name = "StoryOpening";
        line.Position = new Vector2(0, 84);
        line.Size = new Vector2(SaveBook.ArtSize.X, 48);
        AddChild(line);
        _storyStep.Add(line);

        float left = (SaveBook.ArtSize.X - StoryWidth) / 2f;
        for (int i = 0; i < StoryTable.All.Count; i++)
        {
            StoryDef story = StoryTable.All[i];
            var row = new Control
            {
                Name = "Story_" + story.Id,
                Position = new Vector2(left, StoryTop + i * StoryRow),
                Size = new Vector2(StoryWidth, StoryRow - 6f),
                PivotOffset = new Vector2(StoryWidth / 2f, (StoryRow - 6f) / 2f),
                MouseFilter = MouseFilterEnum.Stop,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            Label word = BookInk.Write(story.Word, BookInk.Italic, 44, StoryInk(story.Id), HorizontalAlignment.Center);
            word.Name = "Word";
            word.AddThemeColorOverride("font_outline_color", new Color(0.24f, 0.18f, 0.14f, 0.55f));
            word.AddThemeConstantOverride("outline_size", 2);
            word.Position = new Vector2(0, -4);
            word.Size = new Vector2(StoryWidth, 54);
            row.AddChild(word);
            // Two lines under the word: the story's own, then what its ship gives (from its numbers).
            Label gloss = BookInk.Write(story.Line, BookInk.Italic, 18, new Color(0.26f, 0.21f, 0.24f), HorizontalAlignment.Center);
            gloss.Name = "Line";
            gloss.Position = new Vector2(0, 50);
            gloss.Size = new Vector2(StoryWidth, 22);
            row.AddChild(gloss);
            Label ship = BookInk.Write(ShipGloss(story), BookInk.Hand, 16, new Color(0.26f, 0.21f, 0.24f, 0.82f), HorizontalAlignment.Center);
            ship.Name = "Ship";
            ship.Position = new Vector2(0, 72);
            ship.Size = new Vector2(StoryWidth, 22);
            row.AddChild(ship);
            _storyShips[story.Id] = ship;
            string id = story.Id;
            row.GuiInput += @event => OnStoryInput(id, @event);
            row.MouseEntered += () => HoverStory(id);
            row.MouseExited += () => { if (_hoveredStory == id) HoverStory(null); };
            AddChild(row);
            _storyStep.Add(row);
            _storyRows[id] = row;
            _storyWords[id] = word;
            _storyLines[id] = gloss;
        }
    }

    /// <summary>What a story's row says under its own line: what its ship gives — written from its
    /// numeric file, so it cannot say what the file does not.</summary>
    public static string ShipGloss(StoryDef story)
    {
        try
        {
            return StoryTable.ShipLine(story.Numbers.Ship);
        }
        catch (BalanceException)
        {
            return "";   // the file's own error is the run's boot check's to report
        }
    }

    private void OnStoryInput(string id, InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        _storyRows[id].AcceptEvent();
        ClickStory(id);
    }

    private void HoverStory(string id)
    {
        _hoveredStory = id;
        foreach ((string story, Control row) in _storyRows)
        {
            float lift = story == id ? 1.05f : 1f;
            row.Scale = new Vector2(lift, lift);
            _storyLines[story].Modulate = story == id || id == null ? Colors.White : new Color(1f, 1f, 1f, 0.62f);
            _storyShips[story].Modulate = _storyLines[story].Modulate;
            _storyWords[story].Modulate = story == id || id == null ? Colors.White : new Color(1f, 1f, 1f, 0.72f);
        }
    }

    /// <summary>Click a story (what a click on its row does): it is the story this game tells. A game
    /// with one kingdom to start in starts there at once; any other goes on to the kingdoms.</summary>
    public void ClickStory(string id)
    {
        if (Step != Steps.Story || StoryTable.Of(id) == null) return;
        Story = StoryTable.Of(id).Id;
        if (_onlyWorld != null)
        {
            Chosen?.Invoke(_onlyWorld);
            return;
        }
        ShowStep(Steps.World);
    }

    /// <summary>The arrow at the bottom left: back to the stories, to change the one picked.</summary>
    public void BackToStories()
    {
        if (Step != Steps.World) return;
        Picked = null;
        Story = null;
        ShowStep(Steps.Story);
    }

    /// <summary>The words of a story's row, as shown (read-only, for checks).</summary>
    public string StoryWordShown(string id) => _storyWords.TryGetValue(id, out Label word) && word.IsVisibleInTree() ? word.Text : "";
    public string StoryLineShown(string id) => _storyLines.TryGetValue(id, out Label line) && line.IsVisibleInTree() ? line.Text : "";
    public string StoryShipShown(string id) => _storyShips.TryGetValue(id, out Label ship) && ship.IsVisibleInTree() ? ship.Text : "";
    /// <summary>The line over the kingdoms that says which story was picked ("" in the story step).</summary>
    public string StoryTold => _told != null && _told.Visible ? _told.Text : "";
    public bool BackArrowShown => _back != null && _back.Visible;

    // ================================================================ the kingdom

    private void BuildWorlds(Texture2D seal, Texture2D arrow)
    {
        _told = BookInk.Write("", BookInk.Italic, 24, new Color(0.20f, 0.17f, 0.24f), HorizontalAlignment.Center);
        _told.Name = "StoryTold";
        _told.Position = new Vector2(0, 46);
        _told.Size = new Vector2(SaveBook.ArtSize.X, 32);
        AddChild(_told);
        _worldStep.Add(_told);

        var line = BookInk.Write("A long, long time ago, there was a kingdom called……", BookInk.Italic, 36, new Color(0.20f, 0.17f, 0.24f), HorizontalAlignment.Center);
        line.Name = "Opening";
        line.Position = new Vector2(0, 84);
        line.Size = new Vector2(SaveBook.ArtSize.X, 48);
        AddChild(line);
        _worldStep.Add(line);

        _name = BookInk.Write("", BookInk.Italic, 48, Colors.White, HorizontalAlignment.Center);
        _name.Name = "WorldName";
        _name.AddThemeColorOverride("font_outline_color", new Color(0.24f, 0.18f, 0.14f, 1f));
        _name.AddThemeConstantOverride("outline_size", 3);
        _name.MouseFilter = MouseFilterEnum.Stop;
        _name.MouseDefaultCursorShape = CursorShape.PointingHand;
        _name.GuiInput += OnNameInput;
        AddChild(_name);

        for (int i = 0; i < Worlds.Length; i++)
        {
            Texture2D texture = PageTexture(Worlds[i]);
            Vector2 size = Fit(texture.GetSize(), PageBox);
            Vector2 centre = new(Columns[i % 3], RowsY[i / 3]);
            _rest[i] = centre;
            var shadow = new TextureRect
            {
                Name = "Shadow_" + Worlds[i],
                Texture = texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Size = size,
                PivotOffset = size / 2f,
                Modulate = new Color(0.10f, 0.07f, 0.05f, 0.40f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            AddChild(shadow);
            _shadows[i] = shadow;
            var page = new TextureRect
            {
                Name = "Page_" + Worlds[i],
                Texture = texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Size = size,
                PivotOffset = size / 2f,
                MouseFilter = MouseFilterEnum.Ignore,
                Material = new ShaderMaterial { Shader = BookInk.LockedPage },
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            };
            AddChild(page);
            _pages[i] = page;
            var stamp = new TextureRect
            {
                Name = "Seal_" + Worlds[i],
                Texture = seal,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Size = new Vector2(84, 84),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            AddChild(stamp);
            _seals[i] = stamp;
            _worldStep.Add(shadow);
            _worldStep.Add(page);
            _worldStep.Add(stamp);
        }

        // The way back to the stories: the book's own arrow, at the bottom left (the owner, 2026-12-13:
        // "give a 'left arrow' in the left bottom if the player wants to change the hard level").
        Vector2 arrowSize = arrow?.GetSize() ?? new Vector2(80, 56);
        _back = new TextureButton
        {
            Name = "BackToStories",
            TextureNormal = arrow,
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.Scale,
            Size = arrowSize,
            Position = BackArrowAt - arrowSize / 2f,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "Change the story",
        };
        _back.MouseEntered += () => _back.Modulate = new Color(1.25f, 1.12f, 1.05f);
        _back.MouseExited += () => _back.Modulate = Colors.White;
        _back.Pressed += BackToStories;
        AddChild(_back);
        _worldStep.Add(_back);
        Label caption = BookInk.Write("the story", BookInk.Italic, 17, new Color(0.28f, 0.22f, 0.26f), HorizontalAlignment.Center);
        caption.Name = "BackCaption";
        // Over the arrow: under it the cloud's edge curves in and would cut the word.
        caption.Position = new Vector2(BackArrowAt.X - 56f, BackArrowAt.Y - arrowSize.Y / 2f - 24f);
        caption.Size = new Vector2(112f, 22f);
        AddChild(caption);
        _worldStep.Add(caption);
    }

    /// <summary>Open the bubble, on its first step: the story. <paramref name="isOpen"/> says which
    /// worlds may be picked afterwards. <paramref name="onlyWorld"/>, when given, is the one kingdom this
    /// game can start in (the very first game's): the story is all that is asked.</summary>
    public void Present(Func<string, bool> isOpen, string onlyWorld = null)
    {
        _isOpen = isOpen ?? (_ => true);
        _onlyWorld = string.IsNullOrWhiteSpace(onlyWorld) ? null : onlyWorld;
        Picked = null;
        Story = null;
        _hovered = -1;
        _hint.Text = "";
        Visible = true;
        ShowStep(Steps.Story);
    }

    public void PutAway()
    {
        Visible = false;
        Picked = null;
        Story = null;
        _hovered = -1;
    }

    private void ShowStep(Steps step)
    {
        Step = step;
        foreach (CanvasItem item in _storyStep) item.Visible = step == Steps.Story;
        foreach (CanvasItem item in _worldStep) item.Visible = step == Steps.World;
        _hint.Text = "";
        _hintSeconds = 0f;
        if (step == Steps.Story)
        {
            _name.Visible = false;
            HoverStory(null);
            return;
        }
        StoryDef story = StoryTable.OrDefault(Story);
        _told.Text = $"This is a story about {story.Word}.";
        _told.AddThemeColorOverride("font_color", StoryInk(story.Id));
        Refresh();
    }

    /// <summary>True when this world's page can be picked now.</summary>
    public bool IsOpen(string abbr) => abbr != "CC" && _isOpen(abbr);

    /// <summary>Click a world's page (what a click on it does): pick it, or start if it is picked.</summary>
    public void ClickPage(string abbr)
    {
        if (Step != Steps.World) return;
        if (!IsOpen(abbr))
        {
            ShowHint(abbr == "CC"
                ? "The Cloud Court is not in the world yet."
                : $"Beat the boss of {BookInk.WorldName(abbr)} in a game to open its page.");
            return;
        }
        if (Picked == abbr) { Chosen?.Invoke(abbr); return; }
        Picked = abbr;
        Refresh();
    }

    /// <summary>Click the picked world's name: start there.</summary>
    public void ClickName()
    {
        if (Step == Steps.World && Picked != null) Chosen?.Invoke(Picked);
    }

    /// <summary>The world name shown under the opening line ("Starland?"), or "".</summary>
    public string NameShown => _name.Visible ? _name.Text : "";
    public Color NameColour => _name.GetThemeColor("font_color");
    public bool Sealed(string abbr) => _seals[Array.IndexOf(Worlds, abbr)].Visible;

    private void ShowHint(string text)
    {
        _hint.Text = text;
        _hint.Modulate = Colors.White;
        _hintSeconds = 3f;
    }

    private void Refresh()
    {
        for (int i = 0; i < Worlds.Length; i++)
        {
            bool open = IsOpen(Worlds[i]);
            ((ShaderMaterial)_pages[i].Material).SetShaderParameter("grey", open ? 0f : 1f);
            _seals[i].Visible = !open;
        }
        if (Picked != null)
        {
            _name.Text = BookInk.WorldNameCapital(Picked) + "?";
            _name.AddThemeColorOverride("font_color", BookInk.WorldColour(Picked));
            _name.Visible = true;
            Vector2 size = _name.GetMinimumSize();
            _name.Size = size;
            _name.Position = new Vector2((SaveBook.ArtSize.X - size.X) / 2f, 128f);
        }
        else _name.Visible = false;
        Arrange();
    }

    private void Arrange()
    {
        for (int i = 0; i < Worlds.Length; i++)
        {
            float lift = Worlds[i] == Picked ? PickedLift : i == _hovered && IsOpen(Worlds[i]) ? HoverLift : 1f;
            TextureRect page = _pages[i];
            page.Scale = new Vector2(lift, lift);
            page.Position = _rest[i] - page.Size / 2f;
            _shadows[i].Scale = page.Scale;
            _shadows[i].Position = page.Position + new Vector2(8, 11) * lift;
            _seals[i].Position = _rest[i] - _seals[i].Size / 2f;
        }
    }

    /// <summary>The world page at a point of the stage, or null.</summary>
    public string PageAt(Vector2 art)
    {
        for (int i = 0; i < Worlds.Length; i++)
        {
            Vector2 half = _pages[i].Size * _pages[i].Scale / 2f;
            if (Math.Abs(art.X - _rest[i].X) <= half.X && Math.Abs(art.Y - _rest[i].Y) <= half.Y) return Worlds[i];
        }
        return null;
    }

    /// <summary>Inside the cloud (roughly): what a click outside it dismisses.</summary>
    public static bool InsideBubble(Vector2 art) =>
        new Rect2(40, 20, SaveBook.ArtSize.X - 80, SaveBook.ArtSize.Y - 40).HasPoint(art);

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            if (Step != Steps.World) return;
            int hovered = Array.IndexOf(Worlds, PageAt(motion.Position));
            if (hovered != _hovered) { _hovered = hovered; Arrange(); }
            return;
        }
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click) return;
        AcceptEvent();
        string page = Step == Steps.World ? PageAt(click.Position) : null;
        if (page != null) ClickPage(page);
        else if (!InsideBubble(click.Position)) Dismissed?.Invoke();
    }

    private void OnNameInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            _name.AcceptEvent();
            ClickName();
        }
    }

    public override void _Process(double delta)
    {
        if (_hintSeconds <= 0f) return;
        _hintSeconds -= (float)delta;
        if (_hintSeconds < 0.6f) _hint.Modulate = new Color(1, 1, 1, Math.Max(0f, _hintSeconds / 0.6f));
    }

    private static Vector2 Fit(Vector2 size, Vector2 box)
    {
        float k = Math.Min(box.X / size.X, box.Y / size.Y);
        return size * k;
    }
}
