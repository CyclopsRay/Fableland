using System.Collections.Generic;
using Godot;

/// <summary>
/// The whole view while the field's tape runs back (Pixolotl.gdd, Shift): the picture of the
/// world slips a little on its lines, its colours pull apart at the edges, it pales toward
/// old paper, and a soft band rolls down it — a tape being rewound, not a fight being fought.
/// Above the world and under the HUD, which stays as it is.
///
/// PRESENTATION: it listens for the timeline's <c>world / rewind</c> loop and reads nothing
/// else; a fight is the same with it or without it. One full-rect pass, on only while the
/// loop is (and for the fade after). Within the photosensitivity limits (Feedback.gdd §5.4):
/// nothing here flashes — the wash is steady, the band lifts the picture by a few percent
/// and passes a point less than twice a second — and the moving parts follow the
/// <c>Flash</c> comfort setting down to none.
/// </summary>
public partial class RewindTapeView : CanvasLayer
{
    public const string Action = "rewind";
    private const float FadeIn = 0.12f, FadeOut = 0.22f;

    private const string ShaderCode = @"shader_type canvas_item;

uniform sampler2D screen : hint_screen_texture, filter_linear;
uniform float strength = 0.0;     // 0 off … 1 the tape is running back
uniform float motion = 1.0;       // the comfort setting: 0 leaves only the steady wash
uniform float roll = 0.0;         // seconds the tape has run

void fragment() {
	vec2 uv = SCREEN_UV;
	// Two soft bands roll down the picture; inside one the lines slip sideways.
	float along = fract(uv.y * 2.0 - roll * 0.8);
	float band = smoothstep(0.90, 0.95, along) * (1.0 - smoothstep(0.95, 1.0, along));
	float slip = (sin(uv.y * 180.0 + roll * 9.0) * 0.0009 + band * 0.006) * strength * motion;
	uv.x += slip;
	// The colours pull apart at their edges.
	float split = 0.0022 * strength;
	vec3 colour = vec3(texture(screen, uv + vec2(split, 0.0)).r, texture(screen, uv).g, texture(screen, uv - vec2(split, 0.0)).b);
	// Paled toward old paper, with the lines of a screen over it.
	float grey = dot(colour, vec3(0.299, 0.587, 0.114));
	colour = mix(colour, vec3(grey) * vec3(1.10, 1.00, 0.84), 0.42 * strength);
	colour *= 1.0 - 0.07 * strength * step(0.5, fract(FRAGCOORD.y * 0.5));
	colour += band * 0.05 * strength * motion;
	COLOR = vec4(colour, 1.0);
}
";

    private ColorRect _rect;
    private ShaderMaterial _material;
    private float _strength;
    private float _roll;
    private bool _on;

    /// <summary>How strongly the treatment is on the picture, 0–1 (checks read it).</summary>
    public float Strength => _strength;

    public override void _EnterTree()
    {
        // Paired with _ExitTree — the bus is static and outlives everything (T10 §1).
        CueBus.LoopStarted += OnLoopStarted;
        CueBus.LoopStopped += OnLoopStopped;
    }

    public override void _ExitTree()
    {
        CueBus.LoopStarted -= OnLoopStarted;
        CueBus.LoopStopped -= OnLoopStopped;
    }

    public override void _Ready()
    {
        Layer = 0;      // over the world's canvas, under the HUD's layer
        _material = new ShaderMaterial { Shader = new Shader { Code = ShaderCode } };
        _rect = new ColorRect { Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore };
        _rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_rect);
        Visible = false;
        SetProcess(false);
    }

    private void OnLoopStarted(Cue cue)
    {
        if (cue.Owner != CueOwners.World || cue.Action != Action) return;
        _on = true;
        _roll = 0f;
        Visible = true;
        SetProcess(true);
    }

    private void OnLoopStopped(Cue cue)
    {
        if (cue.Owner != CueOwners.World || cue.Action != Action) return;
        _on = false;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _roll += dt;
        _strength = Mathf.MoveToward(_strength, _on ? 1f : 0f, dt / (_on ? FadeIn : FadeOut));
        _material.SetShaderParameter("strength", _strength);
        _material.SetShaderParameter("motion", FeedbackSettings.Flash);
        _material.SetShaderParameter("roll", _roll);
        if (_on || _strength > 0f) return;
        Visible = false;
        SetProcess(false);
    }

    /// <summary>Whether the shader compiled: one that fails declares no uniforms, and nothing
    /// else would say so (KNOWLEDGE v0.11.3). The headless renderer parses shaders too.</summary>
    public static bool ShaderCompiles()
    {
        var shader = new Shader { Code = ShaderCode };
        var declared = new HashSet<string>();
        foreach (Variant uniform in shader.GetShaderUniformList())
            declared.Add(uniform.AsGodotDictionary()["name"].AsString());
        return declared.Contains("strength") && declared.Contains("motion") && declared.Contains("roll");
    }
}
