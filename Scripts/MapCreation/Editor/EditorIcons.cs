namespace Fableland.MapCreation.Editor;

using System.Collections.Generic;
using Godot;

/// <summary>
/// The map editor's icons (owner, 2026-12-01: "use icons to replace the buttons"): small line
/// drawings kept as SVG text and rasterised at runtime at twice their size, so they stay sharp at
/// the window's stretch and need no imported files. <see cref="Get"/> caches each one.
/// </summary>
public static class EditorIcons
{
    public const int Size = 24;
    private const float Raster = 2f;
    private const string Ink = "#EDE6D6";

    private static readonly Dictionary<string, Texture2D> _cache = new();

    private static readonly Dictionary<string, string> Drawings = new()
    {
        // the tool rail
        ["objects"] = "<path d='M12 3l8 4.5v9L12 21l-8-4.5v-9z'/><path d='M4 7.5l8 4.5 8-4.5M12 12v9'/>",
        ["move"] = "<path d='M12 3v18M3 12h18M9 6l3-3 3 3M9 18l3 3 3-3M6 9l-3 3 3 3M18 9l3 3-3 3'/>",
        ["marquee"] = "<rect x='4' y='5' width='16' height='14' stroke-dasharray='3 2.6'/>",
        ["lasso"] = "<ellipse cx='12' cy='9.5' rx='8' ry='5.5' stroke-dasharray='3 2.6'/><path d='M8.5 14.4c-1.2 1.8-1 3.9 1 5.6'/>",
        ["brush"] = "<path d='M19 3l2 2-9.5 9.5-2-2z'/><path d='M9.5 12.5c-3 0-4.5 1.8-4.5 4 0 1.6-1 2.6-2 3 3.2.6 7.2-.4 8.5-5'/>",
        ["rect"] = "<rect x='4' y='5' width='16' height='14' rx='1' fill='#EDE6D6' fill-opacity='0.35'/>",
        ["bucket"] = "<path d='M4 11l7-7 7 7-7 7z'/><path d='M4 11h14'/><path d='M20 14.5c.6 1.2 1.2 2 1.2 2.8a1.2 1.2 0 0 1-2.4 0c0-.8.6-1.6 1.2-2.8z' fill='#EDE6D6'/>",
        ["eraser"] = "<path d='M3.5 15.5l9-9 7 7-6.5 6.5H8z'/><path d='M8.5 10.5l7 7M8 20h12.5'/>",
        ["eyedrop"] = "<path d='M14.5 3.5l6 6M17.5 6.5l-10 10-3.5 1.5 1.5-3.5 10-10'/>",
        // the collider studio
        ["edit"] = "<path d='M5 3l11 7.5-4.6 1.4-2.4 4.6z'/><rect x='15' y='15' width='5' height='5'/>",
        ["ellipse"] = "<ellipse cx='12' cy='12' rx='9' ry='6'/>",
        ["polygon"] = "<path d='M12 3.5l8 6-3 10H7l-3-10z'/><circle cx='12' cy='3.5' r='1.6' fill='#EDE6D6'/><circle cx='20' cy='9.5' r='1.6' fill='#EDE6D6'/><circle cx='17' cy='19.5' r='1.6' fill='#EDE6D6'/><circle cx='7' cy='19.5' r='1.6' fill='#EDE6D6'/><circle cx='4' cy='9.5' r='1.6' fill='#EDE6D6'/>",
        ["polyline"] = "<path d='M3 18l5-8 5 5 8-10'/>",
        ["bezier"] = "<path d='M4 19C7 5 17 5 20 19'/><path d='M4 19l3-12M20 19l-3-12' stroke-dasharray='2 2'/><circle cx='7' cy='7' r='1.5'/><circle cx='17' cy='7' r='1.5'/>",
        ["capsule"] = "<rect x='7.5' y='3' width='9' height='18' rx='4.5'/>",
        ["topedge"] = "<path d='M3 12l5-6 4 3.5 4-5 5 5.5'/><path d='M3 19h18' stroke-dasharray='2 2.2'/>",
        ["socket"] = "<circle cx='12' cy='12' r='7.5'/><circle cx='12' cy='12' r='2.2' fill='#EDE6D6'/>",
        ["test"] = "<rect x='9' y='3' width='6' height='9' rx='1'/><path d='M12 13.5v5M9.5 16l2.5 2.5 2.5-2.5M4 21h16'/>",
        ["mirror"] = "<path d='M12 3v18' stroke-dasharray='2 2'/><path d='M9.5 7l-6 5 6 5zM14.5 7l6 5-6 5z'/>",
        ["trace"] = "<path d='M6.5 18.5c-3.5-4-.5-12.5 5.5-12.5s9 8.5 5.5 12.5z' stroke-dasharray='2.6 2'/><circle cx='12' cy='6' r='1.5' fill='#EDE6D6'/>",
        ["save"] = "<path d='M5 4h11l3 3v13H5z'/><path d='M8 4v5h7V4M8 20v-6h8v6'/>",
        ["close"] = "<path d='M6 6l12 12M18 6L6 18'/>",
        // the selected object
        ["flip"] = "<path d='M12 3v18' stroke-dasharray='2 2'/><path d='M9.5 7l-6 5 6 5z'/><path d='M14.5 7l6 5-6 5z' fill='#EDE6D6'/>",
        ["duplicate"] = "<rect x='8' y='8' width='12' height='12' rx='1.5'/><path d='M16 8V5.5A1.5 1.5 0 0 0 14.5 4h-9A1.5 1.5 0 0 0 4 5.5v9A1.5 1.5 0 0 0 5.5 16H8'/>",
        ["delete"] = "<path d='M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13M10 11v6M14 11v6'/>",
        ["forward"] = "<rect x='4' y='9' width='11' height='11' rx='1'/><rect x='9' y='4' width='11' height='11' rx='1' fill='#EDE6D6' fill-opacity='0.5'/>",
        ["back"] = "<rect x='9' y='4' width='11' height='11' rx='1'/><rect x='4' y='9' width='11' height='11' rx='1' fill='#EDE6D6' fill-opacity='0.5'/>",
        ["drop"] = "<path d='M12 3v12M8 11l4 4 4-4M4 20h16'/>",
        ["detach"] = "<path d='M9.5 14.5l-2 2a3 3 0 0 1-4-4l2-2M14.5 9.5l2-2a3 3 0 0 1 4 4l-2 2M8 8L5 5M16 16l3 3'/>",
        ["collision"] = "<path d='M4 18l4-11 6 3 6-5' stroke-dasharray='2.4 2'/><path d='M14 21l2-6 5-5-1-1-5 5-6 2z'/>",
        ["studio"] = "<circle cx='12' cy='12' r='3'/><path d='M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M5.3 18.7l2.1-2.1M16.6 7.4l2.1-2.1'/>",
        ["play"] = "<path d='M7 4l13 8-13 8z' fill='#EDE6D6'/>",
        // the top bar
        ["info"] = "<circle cx='12' cy='12' r='9'/><path d='M12 11v6M12 7.4v.4'/>",
        ["grid"] = "<path d='M4 4h16v16H4zM4 9.3h16M4 14.7h16M9.3 4v16M14.7 4v16'/>",
        ["overlay"] = "<rect x='3.5' y='3.5' width='17' height='17' rx='1.5' stroke-dasharray='2.5 2'/><path d='M7 16.5l3.5-6 3 4 2-2.5 2.5 4.5z' fill='#EDE6D6' fill-opacity='0.45'/>",
        ["dice"] = "<rect x='4' y='4' width='16' height='16' rx='3'/><circle cx='8.5' cy='8.5' r='1.3' fill='#EDE6D6'/><circle cx='12' cy='12' r='1.3' fill='#EDE6D6'/><circle cx='15.5' cy='15.5' r='1.3' fill='#EDE6D6'/>",
        ["stamp"] = "<path d='M9.5 3h5v5.5l3 2.5v3h-11v-3l3-2.5z'/><path d='M5 17.5h14v3.5H5z'/>",
        ["back"] = "<path d='M10 6l-6 6 6 6M4 12h16'/>",
        ["star"] = "<path d='M12 3l2.7 5.6 6.1.8-4.4 4.3 1 6.1L12 17l-5.4 2.8 1-6.1L3.2 9.4l6.1-.8z'/>",
    };

    /// <summary>The icon of that name, or null if there is none.</summary>
    public static Texture2D Get(string name)
    {
        if (name == null) return null;
        if (_cache.TryGetValue(name, out Texture2D cached)) return cached;
        Texture2D texture = null;
        if (Drawings.TryGetValue(name, out string body))
        {
            string svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='{Size}' height='{Size}' viewBox='0 0 {Size} {Size}' fill='none' " +
                         $"stroke='{Ink}' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'>{body}</svg>";
            var image = new Image();
            if (image.LoadSvgFromString(svg, Raster) == Error.Ok) texture = ImageTexture.CreateFromImage(image);
        }
        _cache[name] = texture;
        return texture;
    }

    public static bool Has(string name) => name != null && Drawings.ContainsKey(name);

    /// <summary>A square icon button (no text, no Godot tooltip): its name shows after a 1 s hover
    /// (<see cref="HoverName"/>).</summary>
    public static Button Button(string icon, string name, bool toggle = false, float side = 34f)
    {
        var b = new Button
        {
            Icon = Get(icon),
            ToggleMode = toggle,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(side, side),
            IconAlignment = HorizontalAlignment.Center,
            ExpandIcon = true,
        };
        b.AddThemeConstantOverride("icon_max_width", (int)(side - 12f));
        HoverName.Attach(b, name);
        return b;
    }
}

/// <summary>
/// "When the cursor hovers over it, show its name" (owner, 2026-12-01: after 2 s; 2026-12-04: "can
/// reduce to 1 s"): a small label beside an icon after the mouse has rested on it for
/// <see cref="Delay"/> seconds; it goes as the mouse leaves. One label serves the whole editor, on a
/// canvas layer above everything.
/// </summary>
public static class HoverName
{
    public const double Delay = 1.0;

    private static CanvasLayer _layer;
    private static PanelContainer _panel;
    private static Label _label;
    private static Control _over;
    private static ulong _serial;

    /// <summary>The name shown now, or null (the checks read it).</summary>
    public static string Shown => _panel != null && GodotObject.IsInstanceValid(_panel) && _panel.Visible ? _label.Text : null;

    public static void Attach(Control c, string name)
    {
        c.SetMeta("hover_name", name);
        c.MouseEntered += () => Begin(c);
        c.MouseExited += () => End(c);
        c.TreeExiting += () => End(c);
    }

    /// <summary>The name a control will show, or null.</summary>
    public static string NameOf(Control c) => c != null && c.HasMeta("hover_name") ? (string)c.GetMeta("hover_name") : null;

    /// <summary>Changes a control's name (a tool group shows the tool it holds now).</summary>
    public static void Rename(Control c, string name)
    {
        c.SetMeta("hover_name", name);
        if (_over == c && Shown != null) _label.Text = name;
    }

    private static void Begin(Control c)
    {
        _over = c;
        ulong serial = ++_serial;
        if (!c.IsInsideTree()) return;
        c.GetTree().CreateTimer(Delay).Timeout += () =>
        {
            if (serial == _serial && _over == c && GodotObject.IsInstanceValid(c) && c.IsVisibleInTree()) Show(c);
        };
    }

    private static void End(Control c)
    {
        if (_over != c) return;
        _over = null;
        _serial++;
        if (_panel != null && GodotObject.IsInstanceValid(_panel)) _panel.Visible = false;
    }

    /// <summary>Shows the control's name beside it now (the timer's end; the checks call it).</summary>
    public static void Show(Control c)
    {
        if (c == null || !c.IsInsideTree()) return;
        if (_panel == null || !GodotObject.IsInstanceValid(_panel))
        {
            _layer = new CanvasLayer { Layer = 120 };
            c.GetTree().Root.AddChild(_layer);
            _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.07f, 0.06f, 0.95f),
                BorderColor = new Color(0.95f, 0.82f, 0.42f, 0.6f),
                BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
                ContentMarginLeft = 7f, ContentMarginRight = 7f, ContentMarginTop = 3f, ContentMarginBottom = 3f,
            });
            _label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
            _label.AddThemeFontSizeOverride("font_size", 13);
            _panel.AddChild(_label);
            _layer.AddChild(_panel);
        }
        _label.Text = NameOf(c) ?? "";
        _panel.Visible = true;
        _panel.ResetSize();
        Rect2 r = c.GetGlobalRect();
        Vector2 size = _panel.GetCombinedMinimumSize();
        Rect2 view = c.GetViewportRect();
        // Beside the control, on the side with room; never off the window.
        float x = r.End.X + 6f + size.X <= view.Size.X ? r.End.X + 6f : r.Position.X - size.X - 6f;
        float y = Mathf.Clamp(r.Position.Y + (r.Size.Y - size.Y) * 0.5f, 2f, view.Size.Y - size.Y - 2f);
        _panel.Position = new Vector2(Mathf.Max(2f, x), y);
    }

    public static void Hide()
    {
        _over = null;
        _serial++;
        if (_panel != null && GodotObject.IsInstanceValid(_panel)) _panel.Visible = false;
    }
}
