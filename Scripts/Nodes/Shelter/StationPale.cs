using Godot;

namespace Fableland.Shelter;

/// <summary>
/// How a station is drawn when it would take the day's stamina and cannot be used: no stamina is left,
/// or it has been used (NODES §5.0; the owner, 2026-12-14: "the stars will gone and the function gone
/// pale"). A material lent to the station's own drawing: it drains the colour toward a chalky grey and
/// lets the wall show through. <c>Modulate</c> could only darken it, and dark is how a station closed
/// for any other reason is drawn.
/// </summary>
public static class StationPale
{
    private const string ShaderCode = @"shader_type canvas_item;
// A station that cannot be paid for, or has been used (NODES 5.0): its colour drained, half let go.
uniform float pale : hint_range(0.0, 1.0) = 1.0;
void fragment() {
	float grey = dot(COLOR.rgb, vec3(0.299, 0.587, 0.114));
	vec3 washed = mix(vec3(grey), vec3(0.93, 0.91, 0.86), 0.42);
	COLOR.rgb = mix(COLOR.rgb, washed, pale);
	COLOR.a *= mix(1.0, 0.55, pale);
}
";
    private static Shader _shader;
    private static ShaderMaterial _material;

    private static Shader Shader => _shader ??= new Shader { Code = ShaderCode };

    /// <summary>The one material every pale station wears.</summary>
    public static ShaderMaterial Material => _material ??= new ShaderMaterial { Shader = Shader };

    /// <summary>Whether the shader compiled: one that fails declares no uniforms (and draws the station
    /// as if nothing were asked). A headless check can ask this: the dummy renderer parses shaders.</summary>
    public static bool ShaderCompiles() => Shader.GetShaderUniformList().Count > 0;
}
