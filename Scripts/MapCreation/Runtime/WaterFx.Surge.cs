namespace Fableland.MapCreation.Runtime;

using Godot;

public static partial class WaterFx
{
    /// <summary>The tsunami's water (Gameplay.gdd §A.6.1, <c>TsunamiHazard</c>): not a tile's effect but the wave's own.</summary>
    public const string Surge = "surge";

    // surge — the tsunami's painted wave, alive (TsunamiHazard draws it on a quad whose UVs run u from the face, 0, to
    // the end of the wash, 1, and v from the crest, 0, to the floor, 1, and on below the floor):
    //   * the water flows inside its own outline: two copies of the picture drift along the water's way — up the face,
    //     over and down at the crest, back along the wash — and fade in and out by turns (a flow map: every stroke stays
    //     whole, as the generated sea's cross-fade does); the outline itself never moves, because it is the hitbox's;
    //   * the foam twinkles stroke by stroke;
    //   * under the floor its body goes on down in the deep colour (it shows only where the ground falls away: a shore);
    //   * the ground in front hides what is under its top (`ground_tex`: the ground's top along the map in world px,
    //     sampled every `ground_dx` from `ground_x0`), so the wave stands on the walking line and rises out of the sea.
    // `age` is the wave's own clock, so a rewound wave plays back as it played.
    private const string SurgeCode = @"shader_type canvas_item;
uniform float age = 0.0;
uniform float flow = 0.025;     // how far the water drifts in one cycle, in UV
uniform float cycle = 0.9;      // seconds a cycle
uniform float twinkle = 0.07;   // how much a foam stroke brightens and dims
uniform vec4 deep_color : source_color = vec4(0.17, 0.44, 0.56, 1.0);
uniform sampler2D ground_tex : filter_nearest, repeat_disable;
uniform float ground_x0 = 0.0;
uniform float ground_dx = 16.0;
uniform float ground_n = 0.0;   // 0: no ground known, nothing hidden
varying vec4 tint_in;
varying vec2 world;
void vertex() {
	tint_in = COLOR;
	world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}
float hash21(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
vec2 way(vec2 uv) {
	float crest = 1.0 - smoothstep(0.18, 0.42, uv.y);
	float face = (1.0 - smoothstep(0.22, 0.5, uv.x)) * (1.0 - crest);
	float wash = smoothstep(0.35, 0.6, uv.x) * smoothstep(0.45, 0.8, uv.y);
	vec2 w = vec2(0.15, -1.0) * face + vec2(-1.0, 0.45) * crest + vec2(1.0, 0.1) * wash;
	float n = length(w);
	return n > 0.0001 ? w / max(n, 1.0) : vec2(0.0);
}
void fragment() {
	vec2 uv = UV;
	vec4 col;
	if (uv.y <= 1.0) {
		vec4 base = texture(TEXTURE, uv);
		vec2 w = way(uv) * flow;
		float t = age / cycle;
		float p0 = fract(t);
		float p1 = fract(t + 0.5);
		vec4 a = texture(TEXTURE, uv - w * p0);
		vec4 b = texture(TEXTURE, uv - w * p1);
		vec4 moving = mix(a, b, abs(2.0 * p0 - 1.0));
		vec3 rgb = mix(base.rgb, moving.rgb, moving.a);
		float lum = dot(base.rgb, vec3(0.3333));
		vec2 cell = floor(uv * vec2(90.0, 50.0));
		float tw = sin(age * (1.5 + 2.0 * hash21(cell)) + hash21(cell + 7.0) * 6.2832);
		rgb *= 1.0 + twinkle * tw * smoothstep(0.7, 0.9, lum);
		col = vec4(rgb, base.a);
	} else {
		float d = uv.y - 1.0;
		vec4 above = texture(TEXTURE, vec2(uv.x, 1.0 - min(d, 0.3) * 0.5));
		col = vec4(mix(above.rgb, deep_color.rgb, clamp(0.45 + d * 1.5, 0.0, 0.9)), 1.0);
	}
	if (ground_n > 0.0) {
		// read by hand between two samples: a float texture is not filterable on every GPU
		float gx = clamp((world.x - ground_x0) / ground_dx, 0.0, ground_n - 1.0);
		float i0 = floor(gx);
		float g0 = texelFetch(ground_tex, ivec2(int(i0), 0), 0).r;
		float g1 = texelFetch(ground_tex, ivec2(int(min(i0 + 1.0, ground_n - 1.0)), 0), 0).r;
		float gy = mix(g0, g1, gx - i0);
		col.a *= 1.0 - smoothstep(gy - 1.0, gy + 1.0, world.y);
	}
	COLOR = col * tint_in;
}
";

    /// <summary>A material for one wave (its own clock and ground). The shader compiles once.</summary>
    public static ShaderMaterial SurgeMaterial()
    {
        if (!Shaders.TryGetValue(Surge, out Shader shader))
            Shaders[Surge] = shader = new Shader { Code = SurgeCode };
        return new ShaderMaterial { Shader = shader, ResourceName = "water_" + Surge };
    }
}
