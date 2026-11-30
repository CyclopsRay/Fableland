using System;
using Godot;

namespace Fableland.Menu;

/// <summary>
/// The title page (Docs/MainPage.gdd §2–§4): the continent seen from above, cut apart by the
/// VOID into five realms around the typhoon in the middle. Six zones — 1 the Forgotten City
/// (Pixolotl), 2 the Kingdom of Horror (PumpKing), 3 Starland (Cleopastar), 4 the Banboo Maze
/// (Sifu Pangda), 5 the Vanilla Kingdom (Pomegraknight), 6 the typhoon (the VOID king).
///
/// Everything under <c>Stage</c> is placed in the background's own pixels (1792 × 1024) and the
/// stage is scaled to cover the page. The zones are the scene's <c>Zone1</c>…<c>Zone6</c>
/// polygons, drawn along the chasms; a protagonist's own picture counts for its zone, so a
/// figure that reaches over a chasm still answers for its realm. At rest the land is pale and
/// the protagonists still. Hovering a realm crossfades its zone to the land in colour through a
/// mask made from its polygon, and its protagonist floats; the picture itself never changes.
/// Hovering the typhoon wakes the VOID king's smile and turns the cursor into a spiral.
/// What a click does is the menu's business: <see cref="ZonePressed"/>.
/// </summary>
public partial class MainPage : Control
{
    public const int Zones = 6;
    public const int Typhoon = 6;

    /// <summary>The background's size, the stage's unit.</summary>
    public static readonly Vector2 Background = new(1792f, 1024f);

    // Hover timing (the GDD's provisional numbers): a zone wakes in 0.4 s and sleeps in 0.6 s.
    private const float FadeIn = 0.4f;
    private const float FadeOut = 0.6f;
    // A hovered protagonist rises a little and floats, in background pixels and seconds.
    private const float Lift = 10f;
    private const float Bob = 7f;
    private const float BobPeriod = 1.7f;
    // At rest the blurred VOID king is half lost in the storm (the concept's hover demo).
    private const float VoidRestAlpha = 0.55f;
    // A protagonist's picture counts where it is at least this opaque.
    private const float FigureAlpha = 0.35f;
    // The colour masks: one cell per 4 background pixels, softened about 18 px each way.
    private const int MaskStep = 4;
    private const int MaskBlurRadius = 5;

    /// <summary>A click: pressed and released on the same zone (1–6).</summary>
    public event Action<int> ZonePressed;

    /// <summary>While this control is visible the page is covered (the save slots): no zone
    /// answers, and the page darkens under it.</summary>
    public Control Blocker { get; set; }

    /// <summary>The land in colour — what a hovered realm turns back to.</summary>
    [Export] public Texture2D LandInColour { get; set; }

    /// <summary>The zone under the mouse; 0 for none.</summary>
    public int HoveredZone { get; private set; }

    private Node2D _stage;
    private Sprite2D _voidRest, _voidSmile;
    private Control _shade;
    private ShaderMaterial _land;
    private readonly Sprite2D[] _figures = new Sprite2D[Zones];       // zones 1–5; the typhoon has none
    private readonly Vector2[] _figureRest = new Vector2[Zones];
    private readonly Image[] _figureImages = new Image[Zones];
    private readonly Vector2[][] _zones = new Vector2[Zones + 1][];
    private readonly float[] _wake = new float[Zones + 1];             // 0 asleep … 1 awake, per zone
    private readonly float[] _eased = new float[Zones + 1];
    private Vector2 _pointer;
    private int _pressedZone;
    private bool _spiralShown;
    private float _clock;
    private Texture2D _spiral;

    public override void _Ready()
    {
        _stage = GetNode<Node2D>("Stage");
        _stage.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _shade = GetNode<Control>("Shade");
        _shade.Visible = false;
        _voidRest = GetNode<Sprite2D>("Stage/VoidKing");
        _voidSmile = GetNode<Sprite2D>("Stage/VoidKingSmile");
        _voidRest.Texture = Mipmapped(_voidRest.Texture, out _);
        _voidSmile.Texture = Mipmapped(_voidSmile.Texture, out _);
        for (int zone = 1; zone <= Zones; zone++)
            _zones[zone] = GetNode<Polygon2D>($"Stage/Zone{zone}").Polygon;
        for (int zone = 1; zone < Typhoon; zone++)
        {
            Sprite2D figure = GetNode<Sprite2D>($"Stage/Fighter{zone}");
            figure.Texture = Mipmapped(figure.Texture, out _figureImages[zone]);
            _figures[zone] = figure;
            _figureRest[zone] = figure.Position;
        }

        var land = GetNode<Sprite2D>("Stage/Land");
        land.Texture = Mipmapped(land.Texture, out _);
        _land = new ShaderMaterial { Shader = new Shader { Code = LandShader } };
        _land.SetShaderParameter("colour_tex", Mipmapped(LandInColour, out _));
        BuildMasks();
        land.Material = _land;
        _spiral = MakeSpiral(32);

        Resized += Fit;
        Fit();
        Animate(0f);
    }

    public override void _ExitTree() => ShowSpiral(false);

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion) _pointer = motion.Position;
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button) return;
        _pointer = button.Position;
        int zone = Blocked ? 0 : ZoneAt(_pointer);
        if (button.Pressed) _pressedZone = zone;
        else
        {
            if (zone != 0 && zone == _pressedZone) ZonePressed?.Invoke(zone);
            _pressedZone = 0;
        }
        AcceptEvent();
    }

    public override void _Process(double delta)
    {
        bool blocked = Blocked;
        _shade.Visible = blocked;
        // A button, the shade or the slot panel over the page, or the mouse out of the window:
        // the page is not what is under the mouse, so no zone is.
        bool over = !blocked && GetViewport().GuiGetHoveredControl() == this;
        SetHovered(over ? ZoneAt(_pointer) : 0);
        Animate((float)delta);
    }

    private bool Blocked => Blocker != null && Blocker.IsVisibleInTree();

    /// <summary>The zone at a point of the page (its local pixels): a protagonist's picture
    /// first, top one first, then the zone polygons.</summary>
    public int ZoneAt(Vector2 local)
    {
        if (_stage == null) return 0;
        Vector2 point = (local - _stage.Position) / _stage.Scale;
        for (int zone = Typhoon - 1; zone >= 1; zone--)
            if (FigureCovers(zone, point)) return zone;
        for (int zone = 1; zone <= Zones; zone++)
            if (Inside(_zones[zone], point)) return zone;
        return 0;
    }

    /// <summary>Where a background pixel is on the page (local pixels) — for a tool that
    /// points at a zone.</summary>
    public Vector2 PagePoint(Vector2 backgroundPixel) => _stage.Position + backgroundPixel * _stage.Scale;

    /// <summary>The zone's polygon in background pixels.</summary>
    public Vector2[] ZoneOutline(int zone) => zone >= 1 && zone <= Zones ? _zones[zone] : Array.Empty<Vector2>();

    /// <summary>The cursor image shown over the typhoon.</summary>
    public Texture2D SpiralCursor => _spiral;

    private void SetHovered(int zone)
    {
        if (zone == HoveredZone) return;
        HoveredZone = zone;
        ShowSpiral(zone == Typhoon);
        if (zone != 0)
            CueBus.EmitAt(CueOwners.Ui, "hover", GetGlobalTransform() * _pointer, size: 96f);
    }

    private void ShowSpiral(bool show)
    {
        if (show == _spiralShown) return;
        _spiralShown = show;
        // The spiral is the arrow while it shows (the owner: "now just a simple spiral").
        if (show) Input.SetCustomMouseCursor(_spiral, Input.CursorShape.Arrow, _spiral.GetSize() / 2f);
        else Input.SetCustomMouseCursor(null);
    }

    private void Fit()
    {
        if (_stage == null) return;
        float scale = Mathf.Max(Size.X / Background.X, Size.Y / Background.Y);
        _stage.Scale = new Vector2(scale, scale);
        _stage.Position = (Size - Background * scale) / 2f;
    }

    private void Animate(float delta)
    {
        _clock += delta;
        float[] eased = _eased;
        for (int zone = 1; zone <= Zones; zone++)
        {
            float target = zone == HoveredZone ? 1f : 0f;
            float seconds = target > _wake[zone] ? FadeIn : FadeOut;
            _wake[zone] = Mathf.MoveToward(_wake[zone], target, delta / seconds);
            eased[zone] = Mathf.SmoothStep(0f, 1f, _wake[zone]);
        }
        _land.SetShaderParameter("fade_a", new Vector3(eased[1], eased[2], eased[3]));
        _land.SetShaderParameter("fade_b", new Vector2(eased[4], eased[5]));
        float bob = Mathf.Sin(_clock * Mathf.Tau / BobPeriod);
        for (int zone = 1; zone < Typhoon; zone++)
            _figures[zone].Position = _figureRest[zone] + new Vector2(0f, (-Lift + Bob * bob) * eased[zone]);
        _voidRest.Modulate = new Color(1f, 1f, 1f, VoidRestAlpha * (1f - eased[Typhoon]));
        _voidSmile.Modulate = new Color(1f, 1f, 1f, eased[Typhoon]);
    }

    private bool FigureCovers(int zone, Vector2 point)
    {
        Sprite2D figure = _figures[zone];
        Image image = _figureImages[zone];
        if (figure?.Texture == null || image == null) return false;
        Vector2 pixel = (point - figure.Position) / figure.Scale + figure.Texture.GetSize() / 2f;
        int x = Mathf.FloorToInt(pixel.X), y = Mathf.FloorToInt(pixel.Y);
        return x >= 0 && y >= 0 && x < image.GetWidth() && y < image.GetHeight()
            && image.GetPixel(x, y).A >= FigureAlpha;
    }

    /// <summary>Even-odd point in polygon, in plain C#: the masks ask it 600 000 times.</summary>
    private static bool Inside(Vector2[] polygon, Vector2 point)
    {
        if (polygon == null || polygon.Length < 3) return false;
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i], b = polygon[j];
            if ((a.Y > point.Y) != (b.Y > point.Y)
                && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    /// <summary>One soft mask per realm, from its polygon: zones 1–3 in the first texture's
    /// red, green and blue, zones 4–5 in the second's red and green. The typhoon keeps its
    /// black, so it has none.</summary>
    private void BuildMasks()
    {
        int width = (int)Background.X / MaskStep, height = (int)Background.Y / MaskStep;
        var weights = new float[Typhoon][];
        for (int zone = 1; zone < Typhoon; zone++) weights[zone] = new float[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var point = new Vector2((x + 0.5f) * MaskStep, (y + 0.5f) * MaskStep);
                for (int zone = 1; zone < Typhoon; zone++)
                    if (Inside(_zones[zone], point)) { weights[zone][y * width + x] = 1f; break; }
            }
        var first = new byte[width * height * 3];
        var second = new byte[width * height * 3];
        for (int zone = 1; zone < Typhoon; zone++)
        {
            float[] mask = weights[zone];
            for (int pass = 0; pass < 2; pass++) BoxBlur(mask, width, height, MaskBlurRadius);
            byte[] target = zone <= 3 ? first : second;
            int channel = zone <= 3 ? zone - 1 : zone - 4;
            for (int i = 0; i < mask.Length; i++)
                target[i * 3 + channel] = (byte)Mathf.RoundToInt(Mathf.Clamp(mask[i], 0f, 1f) * 255f);
        }
        _land.SetShaderParameter("mask_a", ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgb8, first)));
        _land.SetShaderParameter("mask_b", ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgb8, second)));
    }

    /// <summary>A box blur along both axes, the edges held.</summary>
    private static void BoxBlur(float[] values, int width, int height, int radius)
    {
        var line = new float[Math.Max(width, height)];
        float span = 2 * radius + 1;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++) line[x] = values[y * width + x];
            for (int x = 0; x < width; x++)
            {
                float sum = 0f;
                for (int k = -radius; k <= radius; k++) sum += line[Math.Clamp(x + k, 0, width - 1)];
                values[y * width + x] = sum / span;
            }
        }
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++) line[y] = values[y * width + x];
            for (int y = 0; y < height; y++)
            {
                float sum = 0f;
                for (int k = -radius; k <= radius; k++) sum += line[Math.Clamp(y + k, 0, height - 1)];
                values[y * width + x] = sum / span;
            }
        }
    }

    /// <summary>A texture with mipmaps (the page draws its pictures at a third to two thirds of
    /// their size; `.import` settings do not travel — KNOWLEDGE v0.11.4), and its picture for
    /// reading alpha. Where no picture can be read (headless), the texture as it is.</summary>
    private static Texture2D Mipmapped(Texture2D texture, out Image image)
    {
        image = texture?.GetImage();
        if (image == null || image.IsEmpty()) { image = null; return texture; }
        if (image.IsCompressed() && image.Decompress() != Error.Ok) { image = null; return texture; }
        if (!image.HasMipmaps() && image.GenerateMipmaps() != Error.Ok) return texture;
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>The first spiral cursor (the owner will refine it): two dark arms with a gold
    /// edge winding into a dark eye, so it reads on the pale land and on the storm.</summary>
    private static Texture2D MakeSpiral(int size)
    {
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var dark = new Color(0.07f, 0.04f, 0.09f);
        var gold = new Color(0.93f, 0.76f, 0.38f);
        float centre = (size - 1) / 2f, outer = size / 2f - 1f;
        float pitch = outer / 2.5f;                   // radial gap from one arm to the next
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - centre, dy = y - centre, r = Mathf.Sqrt(dx * dx + dy * dy);
                // Two arms of an Archimedean spiral, half a turn apart: r / pitch - angle / pi is
                // a whole number on an arm, so its distance to the nearest one, times the pitch,
                // is how far along the radius the nearest arm is.
                float turn = r / pitch - Mathf.Atan2(dy, dx) / Mathf.Pi;
                float off = Mathf.Abs(turn - Mathf.Round(turn)) * pitch;
                float fade = 1f - Mathf.SmoothStep(outer - 3f, outer + 0.5f, r);
                float arm = (1f - Mathf.SmoothStep(1.2f, 2.6f, off)) * fade;
                float core = 1f - Mathf.SmoothStep(0.4f, 1.3f, off);
                float eye = 1f - Mathf.SmoothStep(2f, 3.2f, r);
                Color colour = gold.Lerp(dark, Mathf.Max(core, eye));
                image.SetPixel(x, y, new Color(colour, Mathf.Max(arm, eye)));
            }
        return ImageTexture.CreateFromImage(image);
    }

    // The land: the background at rest, each realm crossfaded to the land in colour by its mask.
    // The vertex colour rides in a varying, or a modulate on the sprite would be lost
    // (KNOWLEDGE v0.13.2).
    private const string LandShader = @"
shader_type canvas_item;
uniform sampler2D colour_tex : filter_linear_mipmap;
uniform sampler2D mask_a : filter_linear;
uniform sampler2D mask_b : filter_linear;
uniform vec3 fade_a = vec3(0.0);
uniform vec2 fade_b = vec2(0.0);
varying vec4 tint;
void vertex() { tint = COLOR; }
void fragment() {
	float wake = dot(texture(mask_a, UV).rgb, fade_a) + dot(texture(mask_b, UV).rg, fade_b);
	vec4 rest = texture(TEXTURE, UV);
	COLOR = mix(rest, texture(colour_tex, UV), clamp(wake, 0.0, 1.0)) * tint;
}
";
}
