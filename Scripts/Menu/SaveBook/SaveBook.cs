using System;
using Fableland.Debug;
using Fableland.Map;
using Fableland.Run;
using Fableland.UI;
using Godot;

namespace Fableland.Menu;

/// <summary>
/// The save book (Docs/MainPage.gdd §5b) — the save list as an open book on a lamp-lit desk at
/// the edge of the void (SB-A). One page per save slot, three in all; the arrows at the pages'
/// corners turn them and cycle (page 3 → page 1). A written page shows its save and plays it when
/// clicked; an empty page is blank; an unreadable save is a smudged page. A finished run (won or
/// lost) empties its page — the run itself deletes its slot.
///
/// <para><b>The quill</b> on the post: clicked, it becomes the cursor, standing. On an empty page
/// it starts a new game; on a written one it asks first: "Want to overwrite? The erased campaign
/// will be marked as defeated." Its place on the post, Esc or a right click puts it back. A new game
/// opens the thought bubble (<see cref="WorldPicker"/>): what the story is about — its difficulty —
/// then the kingdom it begins in; the very first game is asked its story only and begins in the
/// Vanilla Kingdom. After the first win (or under DEBUG), the quill on the SEED
/// tag writes a seed from the keyboard for the next new game.</para>
///
/// <para><b>The lamp</b> puts its light out — Endless darkness, the look only (SB-A-DARK: everything
/// dark, a soft light from the right on the pages) — and the book shows Endless darkness's one page
/// instead of the three; clicked again, it lights. The mode and its save are not built.</para>
///
/// <para>Everything is placed in the art's own pixels (<see cref="ArtSize"/>) under <c>Stage</c>,
/// scaled to cover the screen. One entry point: <see cref="Open"/> lays the book over a screen
/// (the title page's zone 5); run as the current scene (the debug page's button, F6) it closes back
/// to the title.</para>
/// </summary>
public partial class SaveBook : Control
{
    public const string ScenePath = "res://Scenes/SaveBook.tscn";
    public const string TitleScenePath = "res://Scenes/Menu.tscn";

    /// <summary>The book's art (SB-A-CLEAN, SB-A-DARK): the stage's unit.</summary>
    public static readonly Vector2 ArtSize = new(1376f, 768f);

    // ---- where things are, in the book's pixels (measured on SB-A-CLEAN) ----
    private static readonly Vector2[] LampOutline =
    {
        new(14, 22), new(70, 0), new(205, 0), new(272, 58), new(256, 140), new(214, 165),
        new(224, 252), new(62, 252), new(80, 165), new(16, 128),
    };
    /// <summary>The quill's place: the feather and the post's head it leans on.</summary>
    private static readonly Vector2[] QuillOutline =
    {
        new(1122, 24), new(1292, 24), new(1302, 118), new(1372, 400), new(1376, 532), new(1298, 532),
        new(1178, 150), new(1120, 156),
    };
    /// <summary>The seed tag on the ribbon: top left, top right, bottom right, bottom left.</summary>
    private static readonly Vector2[] TagOutline = { new(688, 249), new(732, 245), new(751, 337), new(700, 352) };
    /// <summary>Where quill_lit.png / quill_dark.png sit (Tools/mainpage/build_savebook.py QUILL_BOX).</summary>
    private static readonly Vector2 QuillPicture = new(1160, 80);
    public static readonly Vector2 LampCentre = new(140, 110);
    public static readonly Vector2 FlameAt = new(140, 42);
    public static readonly Vector2 QuillCentre = new(1268, 290);
    public static readonly Vector2 TagCentre = new(720, 298);
    public static readonly Vector2 LeftPageCentre = new(470, 380);
    public static readonly Vector2 RightPageCentre = new(930, 380);
    public static readonly Vector2 PreviousArrowAt = new(287, 574);
    public static readonly Vector2 NextArrowAt = new(1160, 590);
    /// <summary>The cursor quill's height on the stage.</summary>
    private const float CursorQuillHeight = 250f;
    private const float DarkSeconds = 0.6f;
    private const float InkSeconds = 0.25f;
    private const int SeedLength = 8;

    // ---- art (assigned in the scene) ----
    [Export] public Texture2D BookLit { get; set; }
    [Export] public Texture2D BookDark { get; set; }
    [Export] public Texture2D QuillLit { get; set; }
    [Export] public Texture2D QuillDark { get; set; }
    [Export] public Texture2D QuillCursor { get; set; }
    [Export] public Texture2D Arrow { get; set; }
    [Export] public Texture2D Bubble { get; set; }
    [Export] public Texture2D Seal { get; set; }
    [Export] public Texture2D DarkLight { get; set; }

    // ---- seams: what the book does to the game; a check replaces them ----
    /// <summary>DEBUG mode — the DBG switch: every world page open, the seed tag writable.</summary>
    public Func<bool> DebugOn { get; set; } = () => DebugManager.Instance?.Enabled == true;
    /// <summary>After a run is loaded or started: go and play it.</summary>
    public Action LeaveForTheGame { get; set; } = () => RunState.Instance?.ResumeLoadedRun();
    /// <summary>A fresh seed for a new game the quill did not write one for.</summary>
    public Func<string> MintSeed { get; set; } = DetRandom.NewSeed;
    /// <summary>Where the pointer is, in the book's pixels, instead of the mouse — a staged
    /// capture shows the quill and the hovers without moving anyone's mouse. Null: the mouse.</summary>
    public Vector2? PointerArt { get; set; }

    /// <summary>The book was closed (when laid over a screen with <see cref="Open"/>).</summary>
    public event Action Closed;

    // ---- state ----
    /// <summary>The slot on show while the lamp is lit (0…2).</summary>
    public int Page { get; private set; }
    /// <summary>The lamp is out: Endless darkness.</summary>
    public bool Dark { get; private set; }
    public bool QuillInHand { get; private set; }
    public bool TypingSeed { get; private set; }
    /// <summary>The seed the quill wrote on the tag for the next new game, or "".</summary>
    public string PendingSeed { get; private set; } = "";
    /// <summary>The slot the overwrite question is about, or -1.</summary>
    public int OverwriteSlot { get; private set; } = -1;
    /// <summary>The slot the world bubble will start a game in, or -1.</summary>
    public int NewGameSlot { get; private set; } = -1;
    public bool AskingOverwrite => _question.Visible;
    public bool PickingWorld => _picker.Visible;
    public BookPage Showing { get; private set; }
    public WorldPicker Picker => _picker;
    /// <summary>The line at the foot of the book ("" when none shows).</summary>
    public string Note => _noteSeconds > 0f ? _note.Text : "";
    /// <summary>What the seed tag says ("" when blank).</summary>
    public string TagText => _tagSeed.Text;
    public Color TagInk => _tagSeed.GetThemeColor("font_color");
    /// <summary>The light going out, 0 (lit) … 1 (dark), as drawn this frame.</summary>
    public float Darkness => _darkness;
    public Control LeftWriting => _leftWriting;
    public Control RightWriting => _rightWriting;
    public TextureRect QuillCursorRect => _cursor;
    public Control Stage => _stage;
    public bool ArrowsShown => _previous.Visible && _next.Visible;

    private Control _stage;
    private TextureRect _darkArt, _quillShade, _quillGlow, _lampGlow, _cursor;
    private CurledPage _leftPage, _rightPage;
    private SubViewport _leftViewport, _rightViewport;
    private Control _leftWriting, _rightWriting;
    private ShaderMaterial _pageLight;
    private Control _tag;
    private Label _tagCaption, _tagSeed;
    private TextureButton _previous, _next;
    private Button _close;
    private Label _note;
    private float _noteSeconds;
    private WorldPicker _picker;
    private Control _question;
    private Button _questionNo;
    private float _darkness;
    private float _ink = 1f;
    private float _clock;
    private string _seedBeforeTyping = "";
    private Image _lightImage;
    private bool _closing;

    /// <summary>Lay the book over a screen, open on a slot's page: the title page's zone 5 opens it
    /// on the first; zone 6, with nothing to continue or a last save that will not load, on that
    /// save's page (v0.13.7). The book closes itself; <see cref="Closed"/> says when.</summary>
    public static SaveBook Open(Node host, int slot = 0)
    {
        var book = GD.Load<PackedScene>(ScenePath).Instantiate<SaveBook>();
        host.AddChild(book);
        if (slot != 0) book.ShowPage(slot);
        return book;
    }

    public override void _Ready()
    {
        SettingsStore.EnsureLoaded();
        MouseFilter = MouseFilterEnum.Stop;
        Build();
        Resized += Fit;
        Fit();
        ShowPage(0);
        UiCues.MarkBack(_close);
        UiCues.MarkBack(_questionNo);
        UiCues.Attach(this);
    }

    public override void _ExitTree()
    {
        if (QuillInHand) Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    // ================================================================ building

    private void Build()
    {
        _stage = new Control { Name = "Stage", Size = ArtSize, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_stage);
        _stage.AddChild(Picture("Lit", BookLit, Vector2.Zero, ArtSize));
        _darkArt = Picture("Dark", BookDark, Vector2.Zero, ArtSize);
        _darkArt.Modulate = new Color(1, 1, 1, 0);
        _stage.AddChild(_darkArt);

        var additive = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _lampGlow = Picture("LampGlow", BookInk.Spot(new Color(1f, 0.78f, 0.42f, 0.9f)), FlameAt - new Vector2(130, 130), new Vector2(260, 260));
        _lampGlow.Material = additive;
        _lampGlow.Modulate = new Color(1, 1, 1, 0);
        _stage.AddChild(_lampGlow);

        Vector2 quillSize = QuillLit?.GetSize() ?? new Vector2(216, 440);
        _quillShade = Picture("QuillShade", QuillLit, QuillPicture, quillSize);
        _quillShade.Visible = false;
        _stage.AddChild(_quillShade);
        _quillGlow = Picture("QuillGlow", QuillLit, QuillPicture, quillSize);
        _quillGlow.Material = additive;
        _quillGlow.Modulate = new Color(1, 1, 1, 0);
        _stage.AddChild(_quillGlow);

        // What is written: two flat pages in viewports of their own, bent onto the paper.
        _pageLight = new ShaderMaterial { Shader = BookInk.PageLight };
        _pageLight.SetShaderParameter("light_map", DarkLight);
        _pageLight.SetShaderParameter("art_size", ArtSize);
        (_leftViewport, _leftWriting) = WritingViewport("LeftWriting");
        (_rightViewport, _rightWriting) = WritingViewport("RightWriting");
        _leftPage = new CurledPage { Name = "LeftPage", Size = ArtSize, Material = _pageLight, TextureFilter = TextureFilterEnum.Linear };
        _rightPage = new CurledPage { Name = "RightPage", Size = ArtSize, Material = _pageLight, TextureFilter = TextureFilterEnum.Linear };
        _stage.AddChild(_leftPage);
        _stage.AddChild(_rightPage);
        _leftPage.Setup(PageShape.Left, _leftViewport.GetTexture());
        _rightPage.Setup(PageShape.Right, _rightViewport.GetTexture());
        _lightImage = DarkLight?.GetImage();

        BuildTag();

        _previous = ArrowButton("PreviousPage", PreviousArrowAt, flip: false);
        _previous.Pressed += () => TurnPage(-1);
        _next = ArrowButton("NextPage", NextArrowAt, flip: true);
        _next.Pressed += () => TurnPage(+1);

        _note = BookInk.Write("", BookInk.Italic, 24, new Color(0.93f, 0.88f, 0.76f), HorizontalAlignment.Center);
        _note.Name = "Note";
        _note.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.04f, 0.04f, 0.9f));
        _note.AddThemeConstantOverride("outline_size", 6);
        _note.Position = new Vector2(0, 694);
        _note.Size = new Vector2(ArtSize.X, 34);
        _note.Visible = false;
        _stage.AddChild(_note);

        _close = new Button { Name = "Close", Text = "Close the book", Flat = true, FocusMode = FocusModeEnum.None };
        _close.AddThemeFontOverride("font", BookInk.Italic);
        _close.AddThemeFontSizeOverride("font_size", 22);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
            _close.AddThemeColorOverride(state, state == "font_hover_color" ? new Color(1f, 0.93f, 0.78f) : new Color(0.80f, 0.74f, 0.62f, 0.9f));
        _close.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.04f, 0.04f, 0.9f));
        _close.AddThemeConstantOverride("outline_size", 5);
        _close.Size = new Vector2(220, 34);
        _close.Position = new Vector2((ArtSize.X - 220) / 2f, 728);
        _close.Pressed += Close;
        _stage.AddChild(_close);

        _picker = new WorldPicker { Name = "WorldPicker" };
        _stage.AddChild(_picker);
        _picker.Build(Bubble, Seal, Arrow);
        _picker.Chosen += OnWorldChosen;
        _picker.Dismissed += () => CloseBubble();

        BuildQuestion();

        _cursor = Picture("QuillCursor", QuillCursor, Vector2.Zero, Vector2.One);
        if (QuillCursor != null)
        {
            Vector2 size = QuillCursor.GetSize() * (CursorQuillHeight / QuillCursor.GetSize().Y);
            _cursor.Size = size;
            _cursor.PivotOffset = new Vector2(size.X / 2f, size.Y);
        }
        _cursor.Visible = false;
        _cursor.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _stage.AddChild(_cursor);
    }

    private static TextureRect Picture(string name, Texture2D texture, Vector2 at, Vector2 size) => new()
    {
        Name = name,
        Texture = texture,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.Scale,
        Position = at,
        Size = size,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    private (SubViewport, Control) WritingViewport(string name)
    {
        var viewport = new SubViewport
        {
            Name = name + "Viewport",
            Size = new Vector2I((int)PageWriting.Size.X, (int)PageWriting.Size.Y),
            TransparentBg = true,
            Disable3D = true,
            GuiDisableInput = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        var writing = new Control { Name = name, Size = PageWriting.Size, MouseFilter = MouseFilterEnum.Ignore };
        viewport.AddChild(writing);
        AddChild(viewport);
        return (viewport, writing);
    }

    private void BuildTag()
    {
        // The tag hangs a little askew: its long side runs about 81° from the page's lines, and
        // the seed reads down it, as SB-A's "SEED" did.
        Vector2 top = (TagOutline[0] + TagOutline[1]) / 2f, bottom = (TagOutline[2] + TagOutline[3]) / 2f;
        float length = top.DistanceTo(bottom) - 14f;
        _tag = new Control
        {
            Name = "SeedTag",
            Size = new Vector2(length, 46),
            PivotOffset = new Vector2(length / 2f, 23),
            Position = TagCentre - new Vector2(length / 2f, 23),
            Rotation = (bottom - top).Angle(),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _tagCaption = BookInk.Write("seed", BookInk.Italic, 11, BookInk.FaintInk, HorizontalAlignment.Center);
        _tagCaption.Position = new Vector2(0, 2);
        _tagCaption.Size = new Vector2(length, 14);
        _tag.AddChild(_tagCaption);
        _tagSeed = BookInk.Write("", BookInk.Hand, 15, BookInk.Ink, HorizontalAlignment.Center);
        _tagSeed.Name = "Seed";
        _tagSeed.Position = new Vector2(-6, 15);
        _tagSeed.Size = new Vector2(length + 12, 22);
        _tag.AddChild(_tagSeed);
        _stage.AddChild(_tag);
    }

    private TextureButton ArrowButton(string name, Vector2 centre, bool flip)
    {
        Vector2 size = Arrow?.GetSize() ?? new Vector2(80, 56);
        var button = new TextureButton
        {
            Name = name,
            TextureNormal = Arrow,
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.Scale,
            FlipH = flip,
            Size = size,
            Position = centre - size / 2f,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = flip ? "Next page" : "Previous page",
        };
        button.MouseEntered += () => button.Modulate = new Color(1.25f, 1.12f, 1.05f);
        button.MouseExited += () => button.Modulate = Colors.White;
        _stage.AddChild(button);
        return button;
    }

    private void BuildQuestion()
    {
        _question = new Control { Name = "OverwriteQuestion", Size = ArtSize, MouseFilter = MouseFilterEnum.Stop, Visible = false };
        _question.AddChild(new ColorRect { Color = new Color(0.02f, 0.02f, 0.03f, 0.45f), Size = ArtSize, MouseFilter = MouseFilterEnum.Ignore });
        var centre = new CenterContainer { Name = "Centre", Size = ArtSize, MouseFilter = MouseFilterEnum.Ignore };
        _question.AddChild(centre);
        var panel = new PanelContainer { Name = "Panel", MouseFilter = MouseFilterEnum.Stop };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.95f, 0.91f, 0.82f),
            BorderColor = new Color(0.34f, 0.23f, 0.15f),
            ShadowColor = new Color(0, 0, 0, 0.45f),
            ShadowSize = 14,
            ContentMarginLeft = 34, ContentMarginRight = 34, ContentMarginTop = 24, ContentMarginBottom = 22,
        };
        style.SetBorderWidthAll(3);
        style.SetCornerRadiusAll(10);
        panel.AddThemeStyleboxOverride("panel", style);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 10);
        var ask = BookInk.Write("Want to overwrite?", BookInk.Italic, 32, BookInk.Ink, HorizontalAlignment.Center);
        ask.Name = "Ask";
        column.AddChild(ask);
        var warn = BookInk.Write("The erased campaign will be marked as defeated.", BookInk.Hand, 22, BookInk.Ink, HorizontalAlignment.Center);
        warn.Name = "Warning";
        column.AddChild(warn);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 40);
        var yes = QuestionButton("Yes");
        yes.Pressed += () => AnswerOverwrite(true);
        _questionNo = QuestionButton("No");
        _questionNo.Pressed += () => AnswerOverwrite(false);
        row.AddChild(yes);
        row.AddChild(_questionNo);
        column.AddChild(row);
        panel.AddChild(column);
        centre.AddChild(panel);
        _stage.AddChild(_question);
    }

    /// <summary>Yes / No in the book's hand, on a slip of darker paper ringed in ink.</summary>
    private static Button QuestionButton(string text)
    {
        var button = new Button { Name = text, Text = text, CustomMinimumSize = new Vector2(124, 46) };
        button.AddThemeFontOverride("font", BookInk.Italic);
        button.AddThemeFontSizeOverride("font_size", 26);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(state, BookInk.Ink);
        (string name, Color fill, int border)[] looks =
        {
            ("normal", new Color(0.88f, 0.82f, 0.70f), 2), ("hover", new Color(0.94f, 0.88f, 0.75f), 2),
            ("pressed", new Color(0.80f, 0.73f, 0.60f), 2), ("focus", new Color(0f, 0f, 0f, 0f), 3),
        };
        foreach ((string name, Color fill, int border) in looks)
        {
            var box = new StyleBoxFlat { BgColor = fill, BorderColor = new Color(BookInk.Ink, name == "focus" ? 0.9f : 0.75f), DrawCenter = name != "focus" };
            box.SetBorderWidthAll(border);
            box.SetCornerRadiusAll(7);
            button.AddThemeStyleboxOverride(name, box);
        }
        return button;
    }

    private void Fit()
    {
        if (_stage == null) return;
        float scale = Mathf.Max(Size.X / ArtSize.X, Size.Y / ArtSize.Y);
        if (scale <= 0f) scale = 1f;
        _stage.Scale = new Vector2(scale, scale);
        _stage.Position = (Size - ArtSize * scale) / 2f;
    }

    /// <summary>A point of the screen (this control's pixels) in the book's pixels.</summary>
    public Vector2 ToArt(Vector2 local) => _stage == null ? local : (local - _stage.Position) / _stage.Scale.X;
    /// <summary>A point of the book on the screen (this control's pixels).</summary>
    public Vector2 FromArt(Vector2 art) => _stage == null ? art : _stage.Position + art * _stage.Scale.X;

    // ================================================================ pages

    /// <summary>Show a slot's page (lamp lit) — read from disk now, so it is what the slot holds.</summary>
    public void ShowPage(int slot)
    {
        Page = ((slot % SaveGameService.SlotCount) + SaveGameService.SlotCount) % SaveGameService.SlotCount;
        Refresh();
    }

    /// <summary>The arrows: one page on or back, cycling.</summary>
    public void TurnPage(int step)
    {
        if (Dark || AskingOverwrite || PickingWorld) return;
        if (TypingSeed) FinishTyping(keep: true);
        ShowPage(Page + step);
        CueBus.EmitAt(CueOwners.Ui, "press", Vector2.Zero, size: 64f);
    }

    /// <summary>Read the page on show again and write it out.</summary>
    public void Refresh()
    {
        Showing = Dark ? BookPage.Endless() : BookPage.Read(Page);
        PageWriting.Write(Showing, _leftWriting, _rightWriting);
        _ink = 0f;
        _previous.Visible = _next.Visible = !Dark;
        ShowTag();
    }

    private void ShowTag()
    {
        string text;
        Color ink;
        if (QuillInHand && (TypingSeed || PendingSeed.Length > 0))
        {
            text = PendingSeed;
            ink = BookInk.WetInk;
        }
        else
        {
            text = Showing?.Kind switch
            {
                BookPage.Kinds.Written => Showing.Seed,
                BookPage.Kinds.Smudged => "?",
                _ => "",
            };
            ink = BookInk.Ink;
        }
        _tagSeed.Text = text;
        _tagSeed.AddThemeColorOverride("font_color", ink);
        _tagCaption.Visible = text.Length > 0 || TypingSeed;
    }

    // ================================================================ input

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            Vector2 art = ToArt(button.Position);
            if (button.ButtonIndex == MouseButton.Left) { ClickAt(art); AcceptEvent(); }
            else if (button.ButtonIndex == MouseButton.Right && QuillInHand) { PutQuillBack(); AcceptEvent(); }
        }
    }

    public override void _Input(InputEvent @event)
    {
        // While the quill writes on the tag, the keyboard is the pen's.
        if (!TypingSeed || @event is not InputEventKey { Pressed: true } key) return;
        GetViewport().SetInputAsHandled();
        if (key.Keycode == Key.Escape) FinishTyping(keep: false);
        else if (key.Keycode is Key.Enter or Key.KpEnter) FinishTyping(keep: true);
        else if (key.Keycode == Key.Backspace) EraseCharacter();
        else if (key.Unicode > 0) TypeCharacter((char)key.Unicode);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.Escape) { Escape(); GetViewport().SetInputAsHandled(); }
        else if (!AskingOverwrite && !PickingWorld && key.Keycode == Key.Left) { TurnPage(-1); GetViewport().SetInputAsHandled(); }
        else if (!AskingOverwrite && !PickingWorld && key.Keycode == Key.Right) { TurnPage(+1); GetViewport().SetInputAsHandled(); }
    }

    /// <summary>Esc: the innermost thing first — the tag being written, the question, the bubble,
    /// the quill — and with nothing open, the book closes.</summary>
    public void Escape()
    {
        if (TypingSeed) FinishTyping(keep: false);
        else if (AskingOverwrite) AnswerOverwrite(false);
        else if (PickingWorld) CloseBubble();
        else if (QuillInHand) PutQuillBack();
        else Close();
    }

    /// <summary>A left click on the book, in its pixels (what a click on the desk does).</summary>
    public void ClickAt(Vector2 art)
    {
        if (AskingOverwrite || PickingWorld) return;
        bool onTag = Geometry2D.IsPointInPolygon(art, TagOutline);
        if (TypingSeed && !onTag) FinishTyping(keep: true);
        if (Geometry2D.IsPointInPolygon(art, LampOutline)) { ToggleLamp(); Cue(art); return; }
        if (Geometry2D.IsPointInPolygon(art, QuillOutline))
        {
            if (QuillInHand) PutQuillBack();
            else TakeQuill();
            Cue(art);
            return;
        }
        if (onTag) { ClickTag(); return; }
        if (PageShape.Left.Contains(art) || PageShape.Right.Contains(art)) { ClickPage(); Cue(art); }
    }

    private static void Cue(Vector2 art) => CueBus.EmitAt(CueOwners.Ui, "press", art, size: 96f);

    // ================================================================ the lamp

    /// <summary>Put the light out, or light it: Endless darkness's look, and its one page.</summary>
    public void ToggleLamp()
    {
        if (TypingSeed) FinishTyping(keep: true);
        Dark = !Dark;
        Refresh();
        if (Dark) Say("Endless darkness — its tale is not written yet.");
    }

    // ================================================================ the quill

    public void TakeQuill()
    {
        if (QuillInHand) return;
        QuillInHand = true;
        PendingSeed = "";
        Input.MouseMode = Input.MouseModeEnum.Hidden;
        _quillShade.Visible = true;
        _cursor.Visible = true;
        PlaceCursor();
        ShowTag();
    }

    public void PutQuillBack()
    {
        if (!QuillInHand) return;
        if (TypingSeed) FinishTyping(keep: false);
        QuillInHand = false;
        PendingSeed = "";
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _quillShade.Visible = false;
        _cursor.Visible = false;
        ShowTag();
    }

    /// <summary>A click on the page on show: with the quill, a new game (asking first over a
    /// written page); without it, a written page plays.</summary>
    public void ClickPage()
    {
        BookPage page = Showing;
        if (page == null) return;
        if (page.Kind == BookPage.Kinds.Endless)
        {
            if (QuillInHand) Say("Endless darkness — its tale is not written yet.");
            return;
        }
        if (QuillInHand)
        {
            if (page.Kind == BookPage.Kinds.Empty) BeginNewGame(page.Slot);
            else AskOverwrite(page.Slot);
            return;
        }
        switch (page.Kind)
        {
            case BookPage.Kinds.Written: PlaySave(page.Slot); break;
            case BookPage.Kinds.Smudged: Say("This page cannot be read. The quill can write a new game over it."); break;
            default: Say("An empty page. Take the quill to begin a new story here."); break;
        }
    }

    private void AskOverwrite(int slot)
    {
        OverwriteSlot = slot;
        _question.Visible = true;
        _questionNo.GrabFocus();     // a stray Enter keeps the save
    }

    /// <summary>The overwrite question's answer: Yes goes on to a new game on that page (the old
    /// one is erased only when the new one starts); No keeps it, the quill still in hand.</summary>
    public void AnswerOverwrite(bool yes)
    {
        int slot = OverwriteSlot;
        OverwriteSlot = -1;
        _question.Visible = false;
        _questionNo.ReleaseFocus();
        if (yes && slot >= 0) BeginNewGame(slot);
    }

    /// <summary>A new game on this page: the bubble asks what the story is about (its difficulty —
    /// the owner, 2026-12-13), then which kingdom it begins in. The very first game ever has one
    /// kingdom to begin in, the Vanilla Kingdom, so it is asked its story only.</summary>
    private void BeginNewGame(int slot)
    {
        NewGameSlot = slot;
        _picker.Present(IsWorldOpen, GameProgress.Current.NewGamesStarted == 0 ? GameProgress.AlwaysOpenWorld : null);
    }

    /// <summary>A world's page is open once its realm's BOSS has been beaten in an earlier game;
    /// the Vanilla Kingdom always; DEBUG opens them all.</summary>
    public bool IsWorldOpen(string abbr) => DebugOn() || GameProgress.Current.HasBeatenBossOf(abbr);

    private void OnWorldChosen(string abbr)
    {
        int slot = NewGameSlot;
        string story = _picker.Story;
        CloseBubble();
        if (slot >= 0) StartGame(slot, abbr, story);
    }

    private void CloseBubble()
    {
        NewGameSlot = -1;
        _picker.PutAway();
    }

    /// <summary>Write a new game on a page: a campaign already there is erased and counts as a
    /// defeat; the run tells <paramref name="story"/> (null: the gentlest) and starts in
    /// <paramref name="homeAbbr"/>'s world with the tag's seed, or a fresh one; then the book leaves
    /// for the game — its map, where the ship waits to land.</summary>
    public void StartGame(int slot, string homeAbbr, string story = null)
    {
        RunState run = RunState.Instance;
        if (run == null) { Say("The run system is unavailable."); return; }
        if (SaveGameService.GetSlotInfo(slot).Occupied)
        {
            GameProgress.NoteRunEnded(won: false);              // "marked as defeated"
            if (!SaveGameService.DeleteSlot(slot, out string deleteError)) { Say(deleteError); Refresh(); return; }
        }
        string seed = PendingSeed.Length > 0 ? PendingSeed : MintSeed();
        if (!run.StartNewRunInSlot(slot, seed, homeAbbr, story ?? Fableland.Data.StoryTable.Default, out string error))
        {
            Say(string.IsNullOrWhiteSpace(error) ? "The new game could not be written." : error);
            Refresh();
            return;
        }
        PutQuillBack();
        Refresh();
        LeaveForTheGame?.Invoke();
    }

    /// <summary>Play a written page's save.</summary>
    public void PlaySave(int slot)
    {
        RunState run = RunState.Instance;
        if (run == null) { Say("The run system is unavailable."); return; }
        if (!run.TryLoadRunFromSlot(slot, out string error))
        {
            Say(string.IsNullOrWhiteSpace(error) ? "This save cannot be played." : error);
            Refresh();
            return;
        }
        LeaveForTheGame?.Invoke();
    }

    // ================================================================ the seed tag

    /// <summary>The tag with the quill: after the first win (or under DEBUG) the keyboard writes a
    /// seed on it for the next new game (the owner's briefs 10 and 13).</summary>
    public void ClickTag()
    {
        if (!QuillInHand || Dark)
        {
            if (!Dark && Showing?.Kind == BookPage.Kinds.Written) Say("The seed this story was written from.");
            return;
        }
        if (TypingSeed) { FinishTyping(keep: true); return; }
        if (GameProgress.Current.Wins == 0 && !DebugOn())
        {
            Say("Win a game once, and the quill can write a seed here.");
            return;
        }
        TypingSeed = true;
        _seedBeforeTyping = PendingSeed;
        PendingSeed = "";
        Say("Type a seed — letters and digits — then Enter.", 30f);
        ShowTag();
    }

    public void TypeCharacter(char c)
    {
        if (!TypingSeed || PendingSeed.Length >= SeedLength) return;
        c = char.ToUpperInvariant(c);
        if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') PendingSeed += c;
        ShowTag();
    }

    public void EraseCharacter()
    {
        if (!TypingSeed || PendingSeed.Length == 0) return;
        PendingSeed = PendingSeed[..^1];
        ShowTag();
    }

    /// <summary>Done writing on the tag: keep the seed for the next new game, or drop what was
    /// typed (Esc) and keep the one written before.</summary>
    public void FinishTyping(bool keep)
    {
        if (!TypingSeed) return;
        TypingSeed = false;
        if (!keep) PendingSeed = _seedBeforeTyping;
        Say(PendingSeed.Length > 0 ? $"The next new game will grow from the seed {PendingSeed}." : "");
        ShowTag();
    }

    // ================================================================ the rest

    /// <summary>Close the book: back to the screen it lies on, or to the title.</summary>
    public void Close()
    {
        if (_closing) return;
        _closing = true;
        PutQuillBack();
        Closed?.Invoke();
        if (IsInsideTree() && GetTree().CurrentScene == this) GetTree().ChangeSceneToFile(TitleScenePath);
        else QueueFree();
    }

    private void Say(string text, float seconds = 3.5f)
    {
        _note.Text = text ?? "";
        _noteSeconds = string.IsNullOrEmpty(text) ? 0f : seconds;
        _note.Visible = _noteSeconds > 0f;
        _note.Modulate = Colors.White;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _clock += dt;
        _darkness = BookInk.Approach(_darkness, Dark ? 1f : 0f, dt / DarkSeconds);
        float dark = Mathf.SmoothStep(0f, 1f, _darkness);
        _darkArt.Modulate = new Color(1, 1, 1, dark);
        _pageLight.SetShaderParameter("darkness", dark);
        _ink = BookInk.Approach(_ink, 1f, dt / InkSeconds);
        var ink = new Color(1, 1, 1, _ink);
        _leftPage.Modulate = ink;
        _rightPage.Modulate = ink;
        _tag.Modulate = LightAt(TagCentre, dark);
        _quillShade.Texture = Dark ? QuillDark : QuillLit;
        _quillGlow.Texture = _quillShade.Texture;

        Vector2 art = Pointer();
        bool free = !AskingOverwrite && !PickingWorld;
        bool overLamp = free && Geometry2D.IsPointInPolygon(art, LampOutline);
        bool overQuill = free && Geometry2D.IsPointInPolygon(art, QuillOutline);
        bool overTag = free && Geometry2D.IsPointInPolygon(art, TagOutline);
        bool overPage = free && (PageShape.Left.Contains(art) || PageShape.Right.Contains(art));
        _lampGlow.Modulate = new Color(Dark ? new Color(1f, 0.45f, 0.2f) : Colors.White,
            BookInk.Approach(_lampGlow.Modulate.A, overLamp ? (Dark ? 0.35f : 0.55f) : 0f, dt * 4f));
        _quillGlow.Modulate = new Color(0.32f, 0.30f, 0.24f, BookInk.Approach(_quillGlow.Modulate.A, overQuill && !QuillInHand ? 1f : 0f, dt * 5f));
        float shade = overQuill ? 0.30f : 0.12f;
        _quillShade.Modulate = Dark ? new Color(shade * 0.5f, shade * 0.55f, shade * 0.7f, 0.95f) : new Color(shade, shade * 0.88f, shade * 0.8f, 0.95f);
        MouseDefaultCursorShape = overLamp || overQuill || overPage || (overTag && QuillInHand) ? CursorShape.PointingHand : CursorShape.Arrow;

        if (QuillInHand) PlaceCursor();
        _cursor.Modulate = Dark ? new Color(0.62f, 0.66f, 0.80f) : Colors.White;
        if (TypingSeed) _tagSeed.Text = PendingSeed + ((int)(_clock * 2.5f) % 2 == 0 ? "|" : " ");

        if (_noteSeconds > 0f)
        {
            _noteSeconds -= dt;
            if (_noteSeconds < 0.6f) _note.Modulate = new Color(1, 1, 1, Math.Max(0f, _noteSeconds / 0.6f));
            if (_noteSeconds <= 0f) _note.Visible = false;
        }
    }

    private Vector2 Pointer() => PointerArt ?? ToArt(GetLocalMousePosition());

    private void PlaceCursor() => _cursor.Position = Pointer() - _cursor.PivotOffset;

    /// <summary>How the darkness relights a point of the book (the light map), for what is not
    /// drawn through the page-light shader.</summary>
    private Color LightAt(Vector2 art, float dark)
    {
        if (_lightImage == null || dark <= 0f) return Colors.White;
        int x = Math.Clamp((int)(art.X / ArtSize.X * _lightImage.GetWidth()), 0, _lightImage.GetWidth() - 1);
        int y = Math.Clamp((int)(art.Y / ArtSize.Y * _lightImage.GetHeight()), 0, _lightImage.GetHeight() - 1);
        Color ratio = _lightImage.GetPixel(x, y);
        return Colors.White.Lerp(new Color(Math.Min(1f, ratio.R * 2f), Math.Min(1f, ratio.G * 2f), Math.Min(1f, ratio.B * 2f)), dark);
    }
}
