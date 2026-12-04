using System;
using Fableland.Map;
using Godot;

namespace Fableland.Menu;

/// <summary>
/// The save book's look in one place (Docs/MainPage.gdd §5b): the ink, the hands it writes in,
/// the worlds' names and colours, and the three small shaders — the page light (Endless darkness
/// relights what is written), the round portrait frame, and a locked world page's grey.
/// </summary>
public static class BookInk
{
    /// <summary>Iron-gall brown, as the concept's "Save 1".</summary>
    public static readonly Color Ink = new(0.20f, 0.13f, 0.09f, 0.93f);
    public static readonly Color FaintInk = new(0.20f, 0.13f, 0.09f, 0.34f);
    /// <summary>A seed being written with the quill: wet, blue-black.</summary>
    public static readonly Color WetInk = new(0.10f, 0.14f, 0.32f, 0.95f);
    /// <summary>"A battle waits": red-brown.</summary>
    public static readonly Color RedInk = new(0.50f, 0.10f, 0.07f, 0.95f);
    public static readonly Color Paper = new(0.94f, 0.89f, 0.79f, 1f);

    private static readonly string[] SerifNames =
    {
        "Palatino", "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "serif",
    };
    private static SystemFont _hand, _italic;

    /// <summary>The book's plain hand (a book serif the machine has).</summary>
    public static Font Hand => _hand ??= new SystemFont { FontNames = SerifNames };
    /// <summary>Headings and the bubble's line.</summary>
    public static Font Italic => _italic ??= new SystemFont { FontNames = SerifNames, FontItalic = true };

    public static Label Write(string text, Font font, int size, Color colour, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = align,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        return label;
    }

    // ---------------------------------------------------------------- worlds

    /// <summary>A world as the book names it ("the Kingdom of Horror"); the Cloud Court, which is
    /// not in the pool yet, by its page; the Hollow Castle, retired into the Kingdom of Horror in
    /// v0.17, for a save that still holds it (`KingdomOfHorror.gdd` §2.4).</summary>
    public static string WorldName(string abbr) => abbr switch
    {
        "VK" => "the Vanilla Kingdom",
        "SL" => "Starland",
        "BM" => "the Banboo Maze",
        "TF" => "the Forgotten City",
        "KH" => "the Kingdom of Horror",
        "CC" => "the Cloud Court",
        "HC" => "the Hollow Castle",
        "TD" => "the Deserted",
        "PL" => "the Palace of LOOING",
        _ => WorldDef.ByAbbr(abbr)?.Name ?? abbr ?? "",
    };

    /// <summary>The name at the start of a line: "The Kingdom of Horror".</summary>
    public static string WorldNameCapital(string abbr)
    {
        string name = WorldName(abbr);
        return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name[1..] : name;
    }

    /// <summary>The Cloud Court's colour: the purple of its page's embroidered silk (the owner's
    /// brief 13), lightened to read on paper as the concept's bubble did — apart from the Palace
    /// of LOOING's purple (0.62, 0.38, 0.78).</summary>
    public static readonly Color CloudCourtColour = new(74 / 255f, 70 / 255f, 140 / 255f);

    /// <summary>A world's symbolic colour (`WorldDef`), the Cloud Court's silk purple.</summary>
    public static Color WorldColour(string abbr) =>
        abbr == "CC" ? CloudCourtColour : WorldDef.ByAbbr(abbr)?.Color ?? new Color(0.4f, 0.4f, 0.4f);

    /// <summary>The colour as ink: deep enough to read on the page.</summary>
    public static Color WorldInk(string abbr)
    {
        Color c = WorldColour(abbr);
        return new Color(c.R * 0.72f, c.G * 0.72f, c.B * 0.72f, 0.95f);
    }

    // ---------------------------------------------------------------- shaders

    /// <summary>The page light. What is written on the book is drawn in the book's own pixels
    /// (<c>VERTEX</c>), so Endless darkness can relight it by the light map — dark ÷ lit, halved —
    /// and the ink dims and cools with the paper under it. <c>darkness</c> 0 is the lamp lit.</summary>
    public const string PageLightCode = @"
shader_type canvas_item;
uniform sampler2D light_map : filter_linear, repeat_disable;
uniform float darkness : hint_range(0.0, 1.0) = 0.0;
uniform vec2 art_size = vec2(1376.0, 768.0);
varying vec2 art_pos;
void vertex() { art_pos = VERTEX; }
void fragment() {
    vec3 ratio = texture(light_map, clamp(art_pos / art_size, vec2(0.0), vec2(1.0))).rgb * 2.0;
    COLOR.rgb *= mix(vec3(1.0), ratio, darkness);
}";

    /// <summary>A portrait or an item in a round ink frame on a paper disc (SB-A's portraits).</summary>
    public const string InkCircleCode = @"
shader_type canvas_item;
uniform vec4 ring_colour : source_color = vec4(0.22, 0.15, 0.10, 0.95);
uniform vec4 backdrop : source_color = vec4(0.94, 0.89, 0.79, 1.0);
uniform float ring_width = 0.07;
uniform float fade = 1.0;
uniform float picture_alpha = 1.0;
void fragment() {
    float r = length(UV - vec2(0.5)) * 2.0;
    float aa = max(fwidth(r) * 1.5, 0.01);
    float disc = 1.0 - smoothstep(1.0 - aa, 1.0, r);
    float ring = smoothstep(1.0 - ring_width - aa, 1.0 - ring_width, r);
    vec4 picture = COLOR;
    vec3 inner = mix(backdrop.rgb, picture.rgb, picture.a * picture_alpha);
    vec3 rgb = mix(inner, ring_colour.rgb, ring * ring_colour.a);
    COLOR = vec4(rgb, disc * fade);
}";

    /// <summary>A world page that is still locked: drained and dimmed.</summary>
    public const string LockedPageCode = @"
shader_type canvas_item;
uniform float grey : hint_range(0.0, 1.0) = 1.0;
void fragment() {
    float l = dot(COLOR.rgb, vec3(0.299, 0.587, 0.114));
    COLOR.rgb = mix(COLOR.rgb, vec3(l) * 0.62, grey);
}";

    private static Shader _pageLight, _inkCircle, _locked;
    public static Shader PageLight => _pageLight ??= new Shader { Code = PageLightCode };
    public static Shader InkCircle => _inkCircle ??= new Shader { Code = InkCircleCode };
    public static Shader LockedPage => _locked ??= new Shader { Code = LockedPageCode };

    /// <summary>True when every shader compiled — a shader that fails declares no uniforms, and
    /// the headless renderer does compile them (KNOWLEDGE v0.11.3).</summary>
    public static bool ShadersCompile(out string failed)
    {
        failed = null;
        foreach ((string name, Shader shader) in new[] { ("page light", PageLight), ("ink circle", InkCircle), ("locked page", LockedPage) })
            if (shader.GetShaderUniformList().Count == 0) { failed = name; return false; }
        return true;
    }

    /// <summary>A plain white pixel, for an ink circle with nothing in it.</summary>
    public static Texture2D Blank => _blank ??= MakeBlank();
    private static Texture2D _blank;
    private static Texture2D MakeBlank()
    {
        Image image = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        image.Fill(new Color(1f, 1f, 1f, 0f));
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A soft round spot: a lamp's glow, an ink blot.</summary>
    public static Texture2D Spot(Color centre, int size = 128)
    {
        var gradient = new Gradient();
        gradient.SetColor(0, centre);
        gradient.SetColor(1, new Color(centre.R, centre.G, centre.B, 0f));
        return new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0f),
            Width = size,
            Height = size,
        };
    }

    /// <summary>Clamp helper for the tween-free fades.</summary>
    public static float Approach(float value, float target, float step) => MathF.Abs(target - value) <= step ? target : value + MathF.Sign(target - value) * step;
}
