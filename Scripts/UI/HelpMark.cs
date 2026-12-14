using Godot;

namespace Fableland.UI;

/// <summary>
/// The question mark beside a window's title (the owner, 2026-12-14: "the current description in the menu
/// is too much. We had that 'question mark' by the title design so when the cursor hover over the
/// questionmark the explaination pops out"). A window says what it is in its title and nothing more; what
/// it would have explained in a paragraph is this mark's: the explanation pops out, under the mark, while
/// the cursor is over it, and goes when the cursor leaves. One pattern for every window: Team Build had
/// the first (an engine tooltip, which waits half a second and wears the engine's look); every window of a
/// shelter's room has one now (<c>ShelterPanels.TitleRow</c>).
///
/// The explanation is a bubble of its own, not the engine's tooltip: it is there the moment the cursor
/// arrives, it wraps at a width the window chooses, it wears the windows' own paper and ink, and a check
/// can ask whether it is out (<see cref="Showing"/>) and what it says. It never takes the mouse, so it
/// cannot hold itself open or hide what is under it from a click. TODO(art): the mark and its bubble.
/// </summary>
public partial class HelpMark : Button
{
    private string _explanation = "";
    private float _widthPx = 430f;
    private Panel _bubble;
    private Label _words;

    /// <summary>The paper's margin round the bubble's words.</summary>
    private static readonly Vector2 Margin = new(14f, 10f);

    /// <summary>What the mark explains: the window's own words, as many sentences as it needs.</summary>
    public string Explanation
    {
        get => _explanation;
        set
        {
            _explanation = value ?? "";
            if (Showing) Place();
        }
    }

    /// <summary>True while the explanation is out: while the cursor is over the mark.</summary>
    public bool Showing => _bubble != null && _bubble.Visible;

    /// <summary>What the bubble says while it is out; "" while it is not.</summary>
    public string ShownText => Showing ? _words.Text : "";

    /// <summary>Where the bubble is while it is out (read-only, for checks).</summary>
    public Rect2 BubbleRect => Showing ? _bubble.GetGlobalRect() : default;

    /// <summary>A mark for a window's title row; its bubble wraps at <paramref name="widthPx"/>.</summary>
    public static HelpMark Create(string explanation, float widthPx = 430f) =>
        new() { Name = "Help", _explanation = explanation ?? "", _widthPx = Mathf.Max(160f, widthPx) };

    public HelpMark()
    {
        Text = "?";
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(28f, 28f);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseDefaultCursorShape = CursorShape.Help;
        AddThemeFontSizeOverride("font_size", 16);
        AddThemeStyleboxOverride("normal", Round(new Color(0.18f, 0.18f, 0.26f), new Color(0.75f, 0.69f, 0.42f)));
        AddThemeStyleboxOverride("hover", Round(new Color(0.30f, 0.25f, 0.16f), new Color(1f, 0.86f, 0.50f)));
        AddThemeStyleboxOverride("pressed", Round(new Color(0.30f, 0.25f, 0.16f), new Color(1f, 0.86f, 0.50f)));
        MouseEntered += Pop;
        MouseExited += Fold;
    }

    public override void _Notification(int what)
    {
        // A window put away with the cursor still on its mark sends no mouse-exit: the bubble goes with it.
        if (what == NotificationVisibilityChanged && !IsVisibleInTree()) Fold();
    }

    private static StyleBoxFlat Round(Color fill, Color border) => new()
    {
        BgColor = fill,
        BorderColor = border,
        BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = 14, CornerRadiusTopRight = 14, CornerRadiusBottomLeft = 14, CornerRadiusBottomRight = 14,
    };

    private void Pop()
    {
        if (string.IsNullOrWhiteSpace(_explanation) || !IsVisibleInTree()) return;
        if (_bubble == null)
        {
            // Its own place on the screen (top level), over everything of its window, and deaf to the mouse.
            // A plain panel, sized by hand: in a container a wrapping label asks for the height of its
            // words at whatever width it has before it is laid out (one letter a line), and the bubble
            // came out thousands of pixels tall (the first run of the check).
            _bubble = new Panel { Name = "Bubble", TopLevel = true, ZIndex = 80, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            _bubble.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.09f, 0.085f, 0.12f, 0.98f),
                BorderColor = new Color(0.78f, 0.68f, 0.39f),
                BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
                CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
                ShadowColor = new Color(0f, 0f, 0f, 0.45f), ShadowSize = 6,
            });
            _words = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
            _words.AddThemeFontSizeOverride("font_size", 15);
            _words.AddThemeColorOverride("font_color", new Color(0.90f, 0.90f, 0.94f));
            _bubble.AddChild(_words);
            AddChild(_bubble);
        }
        _bubble.Visible = true;
        Place();
    }

    /// <summary>Sizes the bubble to its words and stands it under the mark, inside the screen.</summary>
    private void Place()
    {
        _words.Text = _explanation;
        // A wrapping label has no height until it has a width: give it the bubble's width, ask it how
        // many lines its words then take, and size both from that. (The bubble is sized from the count,
        // never from the label's own size read back: a label first shaped at no width keeps asking for
        // that height until it is shaped again.)
        _words.Position = Margin;
        _words.Size = new Vector2(_widthPx, 1f);
        int lines = Mathf.Max(1, _words.GetLineCount());
        float height = lines * _words.GetLineHeight() + (lines - 1) * _words.GetThemeConstant("line_spacing");
        var words = new Vector2(_widthPx, Mathf.Ceil(height) + 2f);
        _words.Size = words;
        Vector2 box = words + Margin * 2f;

        Rect2 mark = GetGlobalRect();
        Vector2 screen = GetViewportRect().Size;
        float x = Mathf.Clamp(mark.Position.X, 8f, Mathf.Max(8f, screen.X - box.X - 8f));
        float under = mark.End.Y + 6f;
        // Under the mark; over it where the screen's foot would cut it.
        float y = under + box.Y <= screen.Y - 8f ? under : Mathf.Max(8f, mark.Position.Y - 6f - box.Y);
        _bubble.Position = new Vector2(x, y);
        _bubble.Size = box;
    }

    private void Fold()
    {
        if (_bubble != null) _bubble.Visible = false;
    }
}
