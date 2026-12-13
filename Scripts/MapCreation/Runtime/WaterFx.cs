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
///   ocean   the generated sea (v0.20, `WaterFx.Ocean.cs`): below `top` (the horizon, a share of
///           the sprite's height) the plate's painting is not shown — the water is drawn from
///           numbers in the plate's manner: rows of brush strokes, a swell rolling toward the
///           viewer, the evening sky on the far water and the sun's path under `sun`
///   sea     a painted strip that drifts (the Kingdom of Horror's swamp and lava strips): two
///           copies of the water below `top` drift a little apart and back and fade in and out
///           by turns, more toward the viewer — every stroke stays whole (sliding rows tore them)
///   ripple  a reflection piece lies in rows of strokes, as the generated sea does: each row swings
///           sideways, the rows roll toward the viewer, and toward its foot the waves break it
///   foam    a foam strip or splash breathes: its opacity and place swing slowly
///   shore   the strand (v0.21, `WaterFx.Shore.cs`): a beach's ground face — wet sand, the wave that runs up and
///           slides back with its painted foam, the shallows — over the painted sand (`GroundFace`, not a tile)
///   sway    the meadow in the wind (v0.21, `WaterFx.Sway.cs`): a grass ground face leans as gusts cross it
///   surge   the tsunami's painted wave (`WaterFx.Surge.cs`; the wave's own, never a tile's): its water flows inside its
///           fixed outline, its foam twinkles, its body goes on under the floor, the ground in front hides its foot
///   mirror  the near water mirrors what the screen shows just above its line (`top`, a share
///           of the sprite's height: the waterline) — the structure, the fighters, foes,
///           effects — squashed, wobbled, tinted and fading with depth. Its tile sits on a
///           front layer, so everything it mirrors is drawn before it.
///
/// The defaults are the Vanilla Kingdom's, tuned on its harbour; a realm sets its own in the
/// prop. Each kind compiles once; each sprite gets its own material (its own settings).
/// </summary>
public static partial class WaterFx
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
uniform float freq = 60.0;      // rows of strokes over the reflection's height (x 0.25)
uniform float gaps = 0.5;       // how much of it the waves take away at its foot
varying vec4 tint_in;
void vertex() { tint_in = COLOR; }
float hash21(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
void fragment() {
	// the reflection lies in rows of strokes, as the generated sea does: each row swings sideways on its own, the
	// rows roll toward the viewer with the swell, and the further from its thing the more strokes the waves break
	float t = TIME;
	float rowf = UV.y * freq * 0.25 - t * 0.35;
	float row = floor(rowf);
	float h = hash21(vec2(row, 3.0));
	float off = (sin(t * (0.9 + 0.8 * h) + h * 6.2832) * 0.7 + (h - 0.5)) * amp * 2.0 * (0.3 + UV.y);
	vec4 c = texture(TEXTURE, UV + vec2(off, 0.0));
	float cell = floor((UV.x + off) * freq * 0.4 * (0.6 + 0.8 * h) + h * 37.0 + t * (h - 0.5) * 0.3);
	float tone = 0.5 + 0.5 * sin(t * 0.7 + hash21(vec2(cell, row)) * 6.2832);
	float broken = step(tone, gaps * smoothstep(0.05, 0.9, UV.y));
	c.a *= mix(1.0, 0.3, broken);
	COLOR = c * tint_in;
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

    /// <summary>A setting <see cref="Apply"/> fills in itself (the sprite's size in metres): a tile never sets it.</summary>
    public const string SizeSetting = "size_m";

    private static readonly Dictionary<string, Shader> Shaders = new();

    /// <summary>The kinds and their code (the content check compiles each).</summary>
    public static IReadOnlyDictionary<string, string> Kinds { get; } = new Dictionary<string, string>
    {
        [Ocean] = OceanCode, [Sea] = SeaCode, [Ripple] = RippleCode, [Foam] = FoamCode, [Mirror] = MirrorCode,
        [Shore] = ShoreCode, [Sway] = SwayCode, [Surge] = SurgeCode,
    };

    /// <summary>A setting <see cref="ApplySpec"/> fills in itself (the strip's size in metres): a face never sets it.</summary>
    public const string StripSetting = "tex_m";

    /// <summary>Gives a ground face's strip its living material (`GroundFaceDef.Fx`, the same `name key=value …` a
    /// tile's prop takes; a value that starts with `res://` is a picture). <paramref name="stripMeters"/> is the
    /// strip's size: a face's effect draws in metres along it.</summary>
    public static ShaderMaterial ApplySpec(CanvasItem strip, string spec, Vector2 stripMeters)
    {
        ShaderMaterial material = MaterialOf(spec);
        if (strip == null || material == null) return null;
        material.SetShaderParameter(StripSetting, stripMeters);
        strip.Material = material;
        return material;
    }

    private static ShaderMaterial MaterialOf(string spec)
    {
        string kind = Parse(spec, out Dictionary<string, string> args);
        if (kind == null || !Kinds.TryGetValue(kind, out string code)) return null;
        if (!Shaders.TryGetValue(kind, out Shader shader))
            Shaders[kind] = shader = new Shader { Code = code };
        var material = new ShaderMaterial { Shader = shader, ResourceName = "water_" + kind };
        foreach (var (key, value) in args)
        {
            if (value.StartsWith('#'))
                material.SetShaderParameter(key, new Color(value));      // a colour: `tint=#6C8B89`
            else if (value.StartsWith("res://"))
                material.SetShaderParameter(key, ResourceLoader.Load<Texture2D>(value));   // a picture: the foam strip
            else if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
                material.SetShaderParameter(key, number);
        }
        return material;
    }

    /// <summary>Gives the sprite its water material when the tile's kind asks for one.</summary>
    public static void Apply(Sprite2D sprite, TileDef def, PlacedTile tile)
    {
        if (sprite == null || def?.Props == null || !def.Props.TryGetValue(TileProps.WaterFx, out string spec)) return;
        ShaderMaterial material = MaterialOf(spec);
        if (material == null) return;
        string kind = Parse(spec, out _);
        // the generated sea draws in metres: the plate's size comes from the tile's footprint
        if (kind == Ocean)
            material.SetShaderParameter(SizeSetting, new Vector2(def.FootprintW, def.FootprintH) * MapGrid.MetersPerCell);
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
            {
                if (!declared.Contains(key)) failures.Add($"{def.Id}: the '{kind}' effect has no setting '{key}'");
                else if (key == SizeSetting) failures.Add($"{def.Id}: '{SizeSetting}' is the tile's footprint, not a setting");
            }
            // the generated sea needs to know where the water begins and where the sun stands over it
            if (kind == Ocean && !(args.ContainsKey("top") && args.ContainsKey("sun")))
                failures.Add($"{def.Id}: the generated sea needs 'top' (the horizon) and 'sun' (the sun's place across the plate)");
        }
        // what the ground face tells a strand whose sand goes down into a sea (`GroundFace.TellDip`, `SeaSheet`)
        foreach (string told in new[] { "dip_x", "dip_y", "sea_m", "shore_x", "over", "sea_hide" })
            if (uniforms.TryGetValue(Shore, out HashSet<string> shore) && shore.Count > 0 && !shore.Contains(told))
                failures.Add($"the '{Shore}' effect has no '{told}' (the ground face sets it where a beach goes down into its sea)");
        // every ground face has its strip, and one that lives names a kind and only settings that kind has
        foreach (GroundFaceDef face in GroundFaces.All)
        {
            if (!ResourceLoader.Exists(face.Texture)) failures.Add($"ground face {face.Id}: no picture at {face.Texture}");
            foreach (string end in face.Ends ?? System.Array.Empty<string>())
                if (!ResourceLoader.Exists(end)) failures.Add($"ground face {face.Id}: no end piece at {end}");
            if (face.Foot != null && !ResourceLoader.Exists(face.Foot)) failures.Add($"ground face {face.Id}: no foot strip at {face.Foot}");
            if (string.IsNullOrWhiteSpace(face.Fx)) continue;
            string kind = Parse(face.Fx, out Dictionary<string, string> args);
            if (kind == null || !uniforms.TryGetValue(kind, out HashSet<string> declared))
            {
                failures.Add($"ground face {face.Id}: unknown effect '{face.Fx}'");
                continue;
            }
            if (!declared.Contains(StripSetting)) failures.Add($"ground face {face.Id}: the '{kind}' effect does not draw along a strip (no '{StripSetting}')");
            foreach (var (key, value) in args)
            {
                if (!declared.Contains(key)) failures.Add($"ground face {face.Id}: the '{kind}' effect has no setting '{key}'");
                else if (key == StripSetting) failures.Add($"ground face {face.Id}: '{StripSetting}' is the strip's size, not a setting");
                else if (value.StartsWith("res://") && !ResourceLoader.Exists(value)) failures.Add($"ground face {face.Id}: no picture at {value}");
            }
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
