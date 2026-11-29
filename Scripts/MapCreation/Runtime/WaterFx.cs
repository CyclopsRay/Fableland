namespace Fableland.MapCreation.Runtime;

using System.Collections.Generic;
using System.Globalization;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// Living water on a map's art — what a still concept shows of water and separated pieces lose
/// (`Docs/Art/RealmRepaintPipeline.md` §10.7). A tile asks for one by its
/// <see cref="TileProps.WaterFx"/> prop, `name key=value …`; <see cref="MapVisualBuilder"/>
/// hands every tile sprite here and this gives the sprite a material, or leaves it alone.
/// Presentation only: nothing here touches what a tile does.
///
///   sea     the sea's strokes: two copies of the water below `top` (a share of the sprite's
///           height) drift a little apart and back and fade in and out by turns, more toward
///           the viewer — every stroke stays whole (sliding rows tore them apart)
///   ripple  a reflection piece breaks into thin streaks that shift a little, smoothly
///   foam    a foam strip or splash breathes: its opacity and place swing slowly
///   mirror  the near water mirrors what the screen shows just above its line (`top`, a share
///           of the sprite's height: the waterline) — the structure, the fighters, foes,
///           effects — squashed, wobbled, tinted and fading with depth. Its tile sits on a
///           front layer, so everything it mirrors is drawn before it.
///
/// The defaults are the Vanilla Kingdom's, tuned on its harbour; a realm sets its own in the
/// prop. Each kind compiles once; each sprite gets its own material (its own settings).
/// </summary>
public static class WaterFx
{
    public const string Sea = "sea", Ripple = "ripple", Foam = "foam", Mirror = "mirror";

    private const string SeaCode = @"shader_type canvas_item;
uniform float top = 0.4;        // where the sea begins, as a share of the sprite's height
uniform float drift = 0.003;    // how far the copies drift at the bottom, in UV
uniform float speed = 0.33;
varying vec4 tint_in;           // the sprite's own modulate (a layer's tint and opacity)
void vertex() { tint_in = COLOR; }
void fragment() {
	vec4 base = texture(TEXTURE, UV);
	float f = clamp((UV.y - top) / max(1.0 - top, 0.001), 0.0, 1.0);
	if (UV.y > top) {
		float d = drift * (0.25 + f);
		float s = sin(TIME * speed + f * 2.0);
		vec4 a = texture(TEXTURE, UV + vec2(d * s, 0.0));
		vec4 b = texture(TEXTURE, UV - vec2(d * 0.7 * s, 0.0));
		base.rgb = mix(base.rgb, a.rgb, 0.22 + 0.18 * sin(TIME * 0.8 + f * 3.0));
		base.rgb = mix(base.rgb, b.rgb, 0.22 + 0.18 * sin(TIME * 0.8 + 3.1416 + f * 3.0));
	}
	COLOR = base * tint_in;
}
";

    private const string RippleCode = @"shader_type canvas_item;
uniform float amp = 0.004;      // sideways shift at the reflection's foot, in UV
uniform float freq = 60.0;      // streaks over the reflection's height
varying vec4 tint_in;
void vertex() { tint_in = COLOR; }
void fragment() {
	float off = sin(TIME * 1.3 + UV.y * freq) * amp * (0.3 + UV.y);
	COLOR = texture(TEXTURE, UV + vec2(off, 0.0)) * tint_in;
}
";

    private const string FoamCode = @"shader_type canvas_item;
uniform float phase = 0.0;
uniform float drift = 0.01;     // sideways swing, in UV
varying vec4 tint_in;
void vertex() { tint_in = COLOR; }
void fragment() {
	vec4 c = texture(TEXTURE, UV + vec2(sin(TIME * 0.6 + phase) * drift, 0.0));
	c.a *= 0.7 + 0.3 * sin(TIME * 0.9 + phase);
	COLOR = c * tint_in;
}
";

    private const string MirrorCode = @"shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_linear;
uniform float top = 0.0;        // the mirror line (the waterline), as a share of the sprite's height
uniform vec4 tint : source_color = vec4(0.42, 0.55, 0.54, 1.0);
uniform float tint_amount = 0.22;
uniform float strength = 0.8;
uniform float squash = 0.8;
uniform float wobble = 0.003;   // sideways shift, in screen UV
uniform float fade = 0.7;
varying vec4 tint_in;
void vertex() { tint_in = COLOR; }
void fragment() {
	float v = UV.y - top;       // below the line, in sprite UV
	if (v < 0.0) {
		COLOR = vec4(0.0);
	} else {
		// screen UV per sprite UV, down the sprite: the line is the waterline wherever the
		// camera is, whatever the zoom
		float k = dFdy(SCREEN_UV.y) / (abs(dFdy(UV.y)) < 1e-6 ? 1e-6 : dFdy(UV.y));
		float d = v * k;
		float depth = v / max(1.0 - top, 0.001);
		float off = sin(TIME * 1.3 + depth * 40.0) * wobble * (0.25 + 0.75 * depth);
		vec3 seen = texture(screen_tex, vec2(SCREEN_UV.x + off, SCREEN_UV.y - d - d / squash)).rgb;
		float a = strength * pow(max(1.0 - depth, 0.0), fade) * texture(TEXTURE, UV).a;
		COLOR = vec4(mix(seen, tint.rgb, tint_amount), a * tint_in.a);
	}
}
";

    private static readonly Dictionary<string, Shader> Shaders = new();

    /// <summary>The kinds and their code (the content check compiles each).</summary>
    public static IReadOnlyDictionary<string, string> Kinds { get; } = new Dictionary<string, string>
    {
        [Sea] = SeaCode, [Ripple] = RippleCode, [Foam] = FoamCode, [Mirror] = MirrorCode,
    };

    /// <summary>Gives the sprite its water material when the tile's kind asks for one.</summary>
    public static void Apply(Sprite2D sprite, TileDef def, PlacedTile tile)
    {
        if (sprite == null || def?.Props == null || !def.Props.TryGetValue(TileProps.WaterFx, out string spec)) return;
        string kind = Parse(spec, out Dictionary<string, string> args);
        if (kind == null || !Kinds.TryGetValue(kind, out string code)) return;
        if (!Shaders.TryGetValue(kind, out Shader shader))
            Shaders[kind] = shader = new Shader { Code = code };
        var material = new ShaderMaterial { Shader = shader, ResourceName = "water_" + kind };
        foreach (var (key, value) in args)
        {
            if (key == "tint")
                material.SetShaderParameter("tint", new Color(value));
            else if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
                material.SetShaderParameter(key, number);
        }
        // copies of one foam strip must not breathe in step: the phase comes from where it lies
        if (kind == Foam && tile != null) material.SetShaderParameter("phase", tile.X * 0.37f + tile.Y * 1.3f);
        sprite.Material = material;
    }

    /// <summary>Every kind compiles — a shader that fails declares no uniforms, and the headless
    /// renderer parses shaders, so a broken one fails here instead of drawing wrong in play
    /// (KNOWLEDGE: the VOID treatment) — and every tile that asks for water names a kind and
    /// only settings that kind has.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        var uniforms = new Dictionary<string, HashSet<string>>();
        foreach (var (kind, code) in Kinds)
        {
            var declared = new HashSet<string>();
            foreach (Variant uniform in new Shader { Code = code }.GetShaderUniformList())
                declared.Add(uniform.AsGodotDictionary()["name"].AsString());
            uniforms[kind] = declared;
            if (declared.Count == 0) failures.Add($"the '{kind}' shader does not compile");
        }
        foreach (TileDef def in TileRegistry.All)
        {
            if (def.Props == null || !def.Props.TryGetValue(TileProps.WaterFx, out string spec)) continue;
            string kind = Parse(spec, out Dictionary<string, string> args);
            if (kind == null || !uniforms.TryGetValue(kind, out HashSet<string> declared))
            {
                failures.Add($"{def.Id}: unknown water effect '{spec}'");
                continue;
            }
            foreach (string key in args.Keys)
                if (!declared.Contains(key)) failures.Add($"{def.Id}: the '{kind}' effect has no setting '{key}'");
        }
        return failures;
    }

    /// <summary>`name key=value key=value` → name and settings (null name when empty).</summary>
    public static string Parse(string spec, out Dictionary<string, string> args)
    {
        args = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(spec)) return null;
        string[] parts = spec.Trim().Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < parts.Length; i++)
        {
            int eq = parts[i].IndexOf('=');
            if (eq > 0) args[parts[i][..eq]] = parts[i][(eq + 1)..];
        }
        return parts[0];
    }
}
