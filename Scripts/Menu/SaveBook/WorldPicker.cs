using System;
using Godot;

namespace Fableland.Menu;

/// <summary>
/// The new game's thought bubble (Docs/MainPage.gdd §5b, the owner's briefs 11–12): "A long, long
/// time ago, there was a kingdom called……" over six little world pages, 3 × 2, each on its own
/// civilisation's paper. Clicking an open page picks it — it lifts, and the world's name appears
/// under the line in its colour with a question mark; the same page again, or the name, starts
/// the game there. A locked page is drained and sealed: its realm's BOSS has not been beaten in an
/// earlier game (DEBUG opens every one). The Cloud Court is not in the world pool yet, so its page
/// stays sealed. Laid out in the book's pixels; a child of the book's stage.
/// </summary>
public partial class WorldPicker : Control
{
    /// <summary>The pages in the bubble's order: top row, then bottom row.</summary>
    public static readonly string[] Worlds = { "VK", "SL", "BM", "TF", "KH", "CC" };

    private static readonly float[] Columns = { 327f, 688f, 1049f };
    private static readonly float[] RowsY = { 330f, 586f };
    private static readonly Vector2 PageBox = new(322f, 240f);
    private const float PickedLift = 1.10f;
    private const float HoverLift = 1.04f;

    /// <summary>The player picked a world twice (or its name): start the game there.</summary>
    public event Action<string> Chosen;
    /// <summary>The bubble was put away without a choice (a click outside it).</summary>
    public event Action Dismissed;

    /// <summary>The world picked so far, or null.</summary>
    public string Picked { get; private set; }

    private Func<string, bool> _isOpen = _ => true;
    private readonly TextureRect[] _pages = new TextureRect[6];
    private readonly TextureRect[] _shadows = new TextureRect[6];
    private readonly TextureRect[] _seals = new TextureRect[6];
    private readonly Vector2[] _rest = new Vector2[6];
    private Label _name;
    private Label _hint;
    private int _hovered = -1;
    private float _hintSeconds;

    public static Texture2D PageTexture(string abbr) => GD.Load<Texture2D>($"res://Assets/Sprites/UI/SaveBook/page_{abbr}.png");

    public void Build(Texture2D bubble, Texture2D seal)
    {
        Size = SaveBook.ArtSize;
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(new ColorRect { Name = "Dim", Color = new Color(0.02f, 0.02f, 0.04f, 0.55f), Size = SaveBook.ArtSize, MouseFilter = MouseFilterEnum.Ignore });
        AddChild(new TextureRect { Name = "Bubble", Texture = bubble, Size = SaveBook.ArtSize, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore });

        var line = BookInk.Write("A long, long time ago, there was a kingdom called……", BookInk.Italic, 36, new Color(0.20f, 0.17f, 0.24f), HorizontalAlignment.Center);
        line.Name = "Opening";
        line.Position = new Vector2(0, 84);
        line.Size = new Vector2(SaveBook.ArtSize.X, 48);
        AddChild(line);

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
        }

        _hint = BookInk.Write("", BookInk.Italic, 24, new Color(0.28f, 0.22f, 0.26f), HorizontalAlignment.Center);
        _hint.Name = "Hint";
        _hint.Position = new Vector2(0, 716);
        _hint.Size = new Vector2(SaveBook.ArtSize.X, 34);
        AddChild(_hint);
        Visible = false;
    }

    /// <summary>Open the bubble. <paramref name="isOpen"/> says which worlds may be picked.</summary>
    public void Present(Func<string, bool> isOpen)
    {
        _isOpen = isOpen ?? (_ => true);
        Picked = null;
        _hovered = -1;
        _hint.Text = "";
        Visible = true;
        Refresh();
    }

    public void PutAway()
    {
        Visible = false;
        Picked = null;
        _hovered = -1;
    }

    /// <summary>True when this world's page can be picked now.</summary>
    public bool IsOpen(string abbr) => abbr != "CC" && _isOpen(abbr);

    /// <summary>Click a world's page (what a click on it does): pick it, or start if it is picked.</summary>
    public void ClickPage(string abbr)
    {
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
        if (Picked != null) Chosen?.Invoke(Picked);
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
            int hovered = Array.IndexOf(Worlds, PageAt(motion.Position));
            if (hovered != _hovered) { _hovered = hovered; Arrange(); }
            return;
        }
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click) return;
        AcceptEvent();
        string page = PageAt(click.Position);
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
