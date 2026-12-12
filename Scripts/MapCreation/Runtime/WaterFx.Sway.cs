namespace Fableland.MapCreation.Runtime;

/// <summary>
/// The meadow in the evening wind (v0.21): the living part of a grass ground face (`GroundFace`, MapCreation.gdd
/// §1.3). The sprite is the painted meadow under the walking line; gusts cross it, and under a gust the grass leans
/// and trembles as it springs back — the deeper (the nearer, the taller) the grass, the more. The top of the strip
/// (`still_m`: the path the fighters stand on) never moves, and the lean is a few centimetres (`reach`): a breath,
/// not a wave. Metres come from `tex_m`, the strip's size, which the face sets.
/// </summary>
public static partial class WaterFx
{
    public const string Sway = "sway";

    private const string SwayCode = @"shader_type canvas_item;
// The meadow in the evening wind: a ground face's painted grass leans as gusts cross it. The texture is the strip.
uniform vec2 tex_m = vec2(34.0, 6.0);      // the strip's size in metres (the face sets it)
uniform float reach = 0.07;                // how far the grass leans, metres
uniform float still_m = 0.6;               // the top of the strip that never moves: the path at the walking line
uniform float speed = 1.0;
varying vec4 tint_in;
void vertex() { tint_in = COLOR; }

float hash21(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float vnoise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x), u.y);
}

void fragment() {
	float x = UV.x * tex_m.x;                 // metres along the meadow
	float y = UV.y * tex_m.y;                 // metres under the walking line
	float t = TIME * speed;
	// gusts cross the meadow; under one the grass leans, and trembles a little as it springs back
	float gust = vnoise(vec2(x * 0.16 - t * 0.5, y * 0.3 + 3.0));
	float lean = (gust - 0.42) * 1.5 + 0.30 * gust * sin(t * 2.6 + x * 1.9 + y * 3.1);
	// the deeper (the nearer, the taller) the grass, the more it moves; tufts move a little apart from each other
	float w = smoothstep(still_m, still_m + 2.2, y);
	float tuft = 0.55 + 0.45 * vnoise(vec2(x * 2.1, y * 1.7));
	vec4 c = texture(TEXTURE, UV + vec2(lean * reach * w * tuft / tex_m.x, 0.0));
	c.rgb *= 1.0 + 0.05 * w * (gust - 0.5);   // a gust shows as a breath of light
	COLOR = c * tint_in;
}
";
}
