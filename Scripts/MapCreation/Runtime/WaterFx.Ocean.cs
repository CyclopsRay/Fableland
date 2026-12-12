namespace Fableland.MapCreation.Runtime;

/// <summary>
/// The generated sea (v0.20, the owner: "water right now is just a background, without any movement. We want it to
/// move, and generate the wave … consider the light (sunset), wave, and reflection, and be as close to the concept").
/// Below the horizon (`top`) nothing of the plate's painting is shown: the water is drawn from numbers, in the
/// plate's own manner — rows of gouache brush strokes, thin at the horizon and taller toward the viewer.
///
///   • the water's own colour by distance: `far_color` at the horizon, `blue_color`, `mid_color`, `near_color`;
///   • brush strokes: lenses that lock together like scales, each with a tone of its own that swings slowly
///     (deep, plain, pale, `light_color`); the rows slide past each other; some keep the far water's lilac;
///   • the swell: long waves that roll toward the viewer; they lift and press the rows and light their near
///     slopes, and their crests catch the light as thin cream strokes;
///   • the light: the evening sky (`sky_color`) lies on the far water, most of it around the sun, and under the
///     sun (`sun`, its place across the plate) runs its path — a column of lit strokes (`sun_color`,
///     `glint_color`) that twinkle and break up toward the viewer.
///
/// The defaults are the Vanilla Kingdom's sunset, measured on its plates (`Docs/Art/RealmRepaintPipeline.md`
/// §10.7). The recipe gives a plate its `top` and its `sun`; `size_m` comes from the tile's footprint.
/// </summary>
public static partial class WaterFx
{
    public const string Ocean = "ocean";

    private const string OceanCode = @"shader_type canvas_item;
uniform float top = 0.4752;        // the horizon, as a share of the sprite's height
uniform float sun = 0.664;         // the sun's place across the sprite (the middle of its light on the water)
uniform vec2 size_m = vec2(38.0, 24.0);   // the sprite's size in metres
uniform vec4 far_color : source_color = vec4(0.604, 0.627, 0.761, 1.0);    // #9AA0C2 hazy lilac at the horizon
uniform vec4 blue_color : source_color = vec4(0.471, 0.624, 0.749, 1.0);   // #789FBF a metre or two down
uniform vec4 mid_color : source_color = vec4(0.478, 0.671, 0.694, 1.0);    // #7AABB1 turquoise
uniform vec4 near_color : source_color = vec4(0.353, 0.588, 0.659, 1.0);   // #5A96A8 teal, toward the viewer
uniform vec4 light_color : source_color = vec4(0.678, 0.773, 0.675, 1.0);  // #ADC5AC the pale strokes
uniform vec4 sky_color : source_color = vec4(0.957, 0.651, 0.667, 1.0);    // #F4A6AA the evening sky on the water
uniform vec4 sun_color : source_color = vec4(0.992, 0.816, 0.647, 1.0);    // #FDD0A5 the sun's path
uniform vec4 glint_color : source_color = vec4(1.0, 0.925, 0.78, 1.0);     // cream
uniform float speed = 1.0;         // how fast everything moves
uniform float stroke = 1.0;        // the size of a brush stroke
uniform float swell = 1.0;         // how strongly the long waves lift and light the rows
uniform float path = 1.0;          // the sun's path: 0 none
uniform float path_width = 1.6;    // its half width at the horizon, metres
uniform float sky_reach = 1.1;     // how far from the horizon the sky lies on the water, metres: 0 none
varying vec4 tint_in;
void vertex() { tint_in = COLOR; }

float hash21(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float vnoise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x), u.y);
}
// two sheets of noise sliding past each other: patches that drift, merge and part
float drifting(vec2 q, vec2 f1, vec2 v1, vec2 f2, vec2 v2, float t, float seed) {
	float n = 0.5 * (vnoise(q * f1 + v1 * t + seed) + vnoise(q * f2 + v2 * t + seed * 1.7 + 13.1));
	return clamp((n - 0.2) / 0.6, 0.0, 1.0);
}
// brush strokes in rows: every stroke a lens with pointed ends, the row above or below showing past it, so the
// strokes lock together like scales. Returns the stroke's tone (it swings slowly, 0..1) and, in `at`, where its
// middle lies (q's units), so what is asked of the place is the same over the whole stroke.
float strokes(vec2 q, float t, float rate, float seed, out vec2 at) {
	float row = floor(q.y);
	float dy = fract(q.y) - 0.5;
	float hr = hash21(vec2(row, seed));
	float cx = q.x * (0.75 + 0.8 * hr) + hr * 91.0 + t * (hr - 0.5) * 0.22;
	float ends = min(fract(cx), 1.0 - fract(cx));
	if (abs(dy) > sqrt(clamp(ends * 2.6, 0.0, 1.0)) * 0.5) {
		row += sign(dy);                      // past the lens: the neighbour row's stroke
		hr = hash21(vec2(row, seed));
		cx = q.x * (0.75 + 0.8 * hr) + hr * 91.0 + t * (hr - 0.5) * 0.22;
	}
	float cell = floor(cx);
	float h = hash21(vec2(cell, row + seed * 7.0));
	float h2 = hash21(vec2(cell + 17.0, row + seed * 3.0));
	at = vec2((cell + 0.5 - hr * 91.0 - t * (hr - 0.5) * 0.22) / (0.75 + 0.8 * hr), row + 0.5);
	return 0.5 + 0.5 * sin(6.2832 * (h + t * rate * (0.6 + 0.8 * h2)));
}

void fragment() {
	vec4 base = texture(TEXTURE, UV);
	float s = (UV.y - top) * size_m.y;            // metres below the horizon
	if (s <= 0.0) {
		COLOR = base * tint_in;
	} else {
		float t = TIME * speed;
		float x = (UV.x - 0.5) * size_m.x;        // metres from the middle
		float xs = (UV.x - sun) * size_m.x;       // metres from under the sun
		// rows of strokes: thin at the horizon, taller toward the viewer; a stroke's length grows too
		float h0 = 0.03 * stroke; float k = 0.03 * stroke;
		float r = log(1.0 + k * s / h0) / k;
		float len = (0.9 + 0.1 * s) * stroke;
		// the swell: long waves that roll toward the viewer; they lift and press the rows as they pass,
		// and their near slopes are lighter
		float roll = r * 0.42 - t * 0.9 + 2.2 * vnoise(vec2(x * 0.09, r * 0.03) + 11.0);
		float lift = sin(roll);
		vec2 q = vec2(x / len, r + 0.42 * swell * lift);
		float fade = 1.0 - smoothstep(0.4, 1.2, fwidth(r));   // rows thinner than a pixel melt into their mean
		// the brush is never straight: the rows and the strokes' ends wander, and their edges are ragged
		vec2 wq = q + (vec2(vnoise(q * vec2(0.9, 0.55) + 3.0), vnoise(q * vec2(0.7, 0.8) + 9.0 + vec2(t * 0.05, 0.0))) - 0.5) * vec2(0.8, 1.2)
			+ (vec2(vnoise(q * vec2(4.1, 3.3) + 5.0), vnoise(q * vec2(3.7, 4.9) + 2.0)) - 0.5) * vec2(0.22, 0.34);

		// the water's own colour, by distance
		vec3 ramp = mix(far_color.rgb, blue_color.rgb, smoothstep(0.2, 1.3, s));
		ramp = mix(ramp, mid_color.rgb, smoothstep(1.2, 3.4, s));
		ramp = mix(ramp, near_color.rgb, smoothstep(3.6, 8.5, s));

		// patches of paint: big light and dark reaches, made of strokes with tones of their own
		vec2 at; vec2 at2; vec2 at3;
		float st = strokes(wq, t, 0.10, 1.0, at);
		float big = drifting(at, vec2(0.30, 0.16), vec2(0.03, -0.02), vec2(0.23, 0.21), vec2(-0.025, -0.015), t, 1.0);
		float st2 = strokes(wq * vec2(1.9, 2.0) + 40.0, t, 0.14, 5.0, at2);
		float f = big * 0.40 + st * 0.35 + st2 * 0.25 + 0.07 * swell * cos(roll) * smoothstep(0.4, 2.0, s);
		float aa = 0.004;
		vec3 deep = ramp * vec3(0.82, 0.92, 0.97);
		vec3 pale = mix(ramp, light_color.rgb, 0.5);
		vec3 col = mix(deep, ramp, smoothstep(0.38 - aa, 0.38 + aa, f));
		col = mix(col, pale, smoothstep(0.56 - aa, 0.56 + aa, f));
		col = mix(col, light_color.rgb, smoothstep(0.70 - aa, 0.70 + aa, f) * smoothstep(1.0, 3.0, s));
		// some strokes keep the far water's lilac, fewer toward the viewer
		float lilac = step(0.80, strokes(wq * vec2(0.8, 1.4) + 310.0, t, 0.06, 23.0, at3)) * (1.0 - smoothstep(2.0, 7.5, s));
		col = mix(col, mix(col, far_color.rgb, 0.6), lilac);

		// the crests of the swell catch the light as thin strokes
		float cs = strokes(wq * vec2(1.6, 4.0) + 77.0, t, 0.3, 9.0, at3);
		float crest = smoothstep(0.35, 0.95, cos(roll - 0.6));
		float glint = step(0.6, crest) * step(0.88, cs) * smoothstep(0.8, 2.5, s);
		col = mix(col, mix(light_color.rgb, glint_color.rgb, 0.5), glint * 0.9);

		// the evening sky lying on the far water, most of it around the sun
		float glow = exp(-s / max(sky_reach, 0.001)) * step(0.001, sky_reach) * (0.40 + 0.60 * exp(-(xs * xs) / 144.0));
		float pk = strokes(wq * vec2(0.45, 1.0) + 150.0, t, 0.08, 13.0, at3);
		float pink = step(1.0 - glow, pk * 0.8 + big * 0.2);
		col = mix(col, mix(sky_color.rgb, far_color.rgb, 0.12), pink * 0.92);

		// the sun's path: a column of lit strokes under the sun, breaking up toward the viewer
		float gs = strokes(wq * vec2(1.25, 1.5) + 200.0, t, 0.35, 17.0, at3) * 0.7 + st2 * 0.3;
		float gx = (at3.x - 200.0) / 1.25 * len - (sun - 0.5) * size_m.x;      // the stroke's middle, metres from under the sun
		float w = path_width + 0.20 * s;
		float column = exp(-(gx * gx) / (w * w));
		float lit = column * mix(1.0, 0.62, smoothstep(0.0, 9.0, s)) * clamp(path, 0.0, 1.0);
		float over = gs - (1.0 - lit * 0.98);
		vec3 lane = mix(sky_color.rgb, sun_color.rgb, step(0.12, over));
		lane = mix(lane, glint_color.rgb, step(0.42, over) * step(0.35, column));
		col = mix(col, lane, step(0.0, over));

		col = mix(ramp, col, fade);
		// the paper's tooth: a still grain, as the painted plates have
		col *= 0.985 + 0.03 * vnoise(vec2(UV.x * size_m.x, UV.y * size_m.y) * 37.0);
		COLOR = vec4(col, base.a) * tint_in;
	}
}
";
}
