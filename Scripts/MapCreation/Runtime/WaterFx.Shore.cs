namespace Fableland.MapCreation.Runtime;

/// <summary>
/// The strand (v0.21, the owner: "In the front view we see the sea wave on the beach which is very beautiful"): the
/// living part of a beach's ground face (`GroundFace`, MapCreation.gdd §1.3). The sprite is the painted sand, seen
/// from the sea side under the walking line; over it this draws, from numbers,
///
///   • the wet sand: darker where the waves reach, glossy with the evening sky where the water has just left;
///   • the wave: two trains of waves out of step, each running up the sand fast and sliding back slowly, each wave
///     with a strength of its own, the beach's scallops letting it further up here and less there;
///   • the foam: a PAINTED foam strip (`foam_tex`, the realm's foam kit) laid along each wave's edge — tall and
///     bright as it runs up, thin and broken as it slides back — a second line trailing behind, the breaker that
///     comes in before the next wave, lace left on the water;
///   • the shallows: thin water that shows the sand's ripples, then the sea in the generated sea's own rows of
///     brush strokes (`WaterFx.Ocean`), deeper toward the viewer, the sun's path lying on it under the sun (`sun`,
///     its place across the SCREEN, so the path on the strand continues the one on the sea behind).
///
/// The top of the band stays dry sand (`line` − `reach` and the scallops: 2 m at the defaults): what moves stays
/// away from the fighters' feet. Metres come from `tex_m`, the strip's size, which the face sets.
/// </summary>
public static partial class WaterFx
{
    public const string Shore = "shore";

    private const string ShoreCode = @"shader_type canvas_item;
// The strand: a beach seen from the sea side, under the walking line. The texture is the painted sand; the wet
// edge, the wave that runs up and slides back, and the shallows are drawn over it.
uniform vec2 tex_m = vec2(34.0, 6.0);      // the strip's size in metres (the face sets it)
uniform sampler2D foam_tex : repeat_enable, filter_linear;   // a painted foam strip
uniform float foam_len = 6.0;              // metres of shore one foam strip covers
uniform float line = 3.25;                 // the mean waterline, metres under the walking line
uniform float reach = 0.95;                // how far a wave runs up and back from it, metres
uniform float period = 7.0;                // seconds a wave
uniform float sun = 0.675;                 // the sun's place across the screen (0 left, 1 right)
uniform float view_m = 36.0;               // the screen's width in metres
uniform float speed = 1.0;
// The sand may go down into the sea along the beach (the face sets these; none: the beach is level). Its line is
// straight between up to four points: dip_x metres along the strip, dip_y metres under the walking line. The sea's
// level is sea_m under the walking line, and the sand reaches it at shore_x; from bend_m before that the wave's edge
// sweeps up the band to meet it.
uniform vec4 dip_x = vec4(0.0);
uniform vec4 dip_y = vec4(0.0);
uniform float sea_m = 0.0;
uniform float shore_x = 1000000.0;
uniform float bend_m = 11.0;
// The same sea OVER the ground that has gone under it, in front of whoever swims there (the face lays that sheet
// from the sea's level down to the sand): `over` is 1 on that sheet and 0 on the strand itself; `sea_hide` is how
// much of what is behind the sheet its palest strokes hide.
uniform float over = 0.0;
uniform float sea_hide = 0.55;
uniform vec4 shallow_color : source_color = vec4(0.565, 0.827, 0.796, 1.0);   // #90D3CB over the sand
uniform vec4 water_color : source_color = vec4(0.353, 0.690, 0.722, 1.0);     // #5AB0B8
uniform vec4 deep_color : source_color = vec4(0.212, 0.529, 0.627, 1.0);      // #3687A0 toward the viewer
uniform vec4 light_color : source_color = vec4(0.741, 0.898, 0.851, 1.0);     // #BDE5D9 the pale strokes
uniform vec4 foam_color : source_color = vec4(1.0, 0.98, 0.945, 1.0);
uniform vec4 sky_color : source_color = vec4(0.957, 0.651, 0.667, 1.0);       // #F4A6AA the evening sky
uniform vec4 sun_color : source_color = vec4(0.992, 0.816, 0.647, 1.0);       // #FDD0A5
uniform vec4 glint_color : source_color = vec4(1.0, 0.925, 0.78, 1.0);
varying vec4 tint_in;
void vertex() { tint_in = COLOR; }

float hash21(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float vnoise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x), u.y);
}
// brush strokes in rows, as the generated sea lays them: lenses that lock together, each with a tone of its own
float strokes(vec2 q, float t, float rate, float seed, out vec2 at) {
	float row = floor(q.y);
	float dy = fract(q.y) - 0.5;
	float hr = hash21(vec2(row, seed));
	float cx = q.x * (0.75 + 0.8 * hr) + hr * 91.0 + t * (hr - 0.5) * 0.22;
	float ends = min(fract(cx), 1.0 - fract(cx));
	if (abs(dy) > sqrt(clamp(ends * 2.6, 0.0, 1.0)) * 0.5) {
		row += sign(dy);
		hr = hash21(vec2(row, seed));
		cx = q.x * (0.75 + 0.8 * hr) + hr * 91.0 + t * (hr - 0.5) * 0.22;
	}
	float cell = floor(cx);
	float h = hash21(vec2(cell, row + seed * 7.0));
	float h2 = hash21(vec2(cell + 17.0, row + seed * 3.0));
	at = vec2((cell + 0.5 - hr * 91.0 - t * (hr - 0.5) * 0.22) / (0.75 + 0.8 * hr), row + 0.5);
	return 0.5 + 0.5 * sin(6.2832 * (h + t * rate * (0.6 + 0.8 * h2)));
}
// how far the sand has dropped under the walking line at x
float fall_at(float x) {
	if (x <= dip_x.x) return dip_y.x;
	if (x <= dip_x.y) return mix(dip_y.x, dip_y.y, (x - dip_x.x) / max(dip_x.y - dip_x.x, 0.001));
	if (x <= dip_x.z) return mix(dip_y.y, dip_y.z, (x - dip_x.y) / max(dip_x.z - dip_x.y, 0.001));
	if (x <= dip_x.w) return mix(dip_y.z, dip_y.w, (x - dip_x.z) / max(dip_x.w - dip_x.z, 0.001));
	return dip_y.w;
}
// the beach's own scallops: where the sand lets the water further up
float cusps(float x) {
	return 0.20 * sin(x * 0.55 + 2.6 * vnoise(vec2(x * 0.2, 3.0))) + 0.30 * (vnoise(vec2(x * 0.45, 7.0)) - 0.5)
		+ 0.07 * (vnoise(vec2(x * 2.6, 11.0)) - 0.5);
}
// one train of waves: where its edge lies on the sand at x (metres under the walking line). `age` is the wave's
// age, 0 as it starts to run up and 1 as the next arrives; `power` its own strength
float wave_edge(float x, float t, float per, float seed, float mid, float swing, float keep, out float age, out float power) {
	float along = 0.22 * vnoise(vec2(x * 0.05, seed)) + x * 0.006;     // it reaches the sand a little later along the beach
	float ph = t / per + along + seed * 0.37;
	age = fract(ph);
	power = 0.55 + 0.45 * hash21(vec2(floor(ph), seed));
	float up = clamp(age / 0.30, 0.0, 1.0);
	float back = clamp((age - 0.30) / 0.70, 0.0, 1.0);
	float s = age < 0.30 ? 1.0 - (1.0 - up) * (1.0 - up) : 1.0 - back * back * (3.0 - 2.0 * back);
	// keep: 1 on the level beach, 0 where the sand has gone down to the sea's level (the edge is at that level
	// there: the shore itself), less under it (all of the band is sea)
	return sea_m + (mid - sea_m) * keep + (swing * (1.0 - 2.0 * s * power) + cusps(x)) * clamp(keep, 0.2, 1.0);
}
// painted foam along an edge, `w` metres seaward of it. The strip's foam stands on a base line a quarter down its
// picture, its crests toward the land; `tall` scales it (1: as painted, 0.45 m of crest)
vec4 foam_at(float x, float w, float tall, float slide) {
	vec2 uv = vec2(x / (foam_len * mix(1.0, tall, 0.5)) + slide, 0.235 + (w - 0.05) / (2.0 * tall));
	vec4 f = texture(foam_tex, uv);
	f.a *= step(0.0, uv.y) * step(uv.y, 0.5);
	return f;
}

// The sea in strokes at a place (x metres along the beach, y under the walking line): rows of strokes running in
// toward the sand, the evening sky on some, the sun's path under the sun. `sea` is how far out it is (0 the
// shallows, 1 toward the viewer), `column` how near the sun's path. Out: how pale the stroke is (0 deep .. 1 light),
// and the warped place the strokes were laid at (what rides on them is laid there too).
vec3 sea_at(float x, float y, float t, float sea, float column, out float pale_share, out vec2 wq, out float st2) {
	vec3 ramp = mix(shallow_color.rgb, water_color.rgb, smoothstep(0.15, 0.75, sea));
	ramp = mix(ramp, deep_color.rgb, smoothstep(0.55, 1.0, sea));
	float r = y * 4.0 + t * 0.55 + 0.5 * sin(y * 1.7 - t * 0.9 + 3.0 * vnoise(vec2(x * 0.12, 5.0)));
	vec2 q = vec2(x / 2.2, r);
	wq = q + (vec2(vnoise(q * vec2(0.9, 0.55) + 3.0), vnoise(q * vec2(0.7, 0.8) + 9.0)) - 0.5) * vec2(0.8, 1.2)
		+ (vec2(vnoise(q * vec2(4.1, 3.3) + 5.0), vnoise(q * vec2(3.7, 4.9) + 2.0)) - 0.5) * vec2(0.22, 0.34);
	vec2 at; vec2 at2; vec2 at3;
	float st = strokes(wq, t, 0.10, 1.0, at);
	float big = 0.5 * (vnoise(at * vec2(0.30, 0.16) + vec2(0.03, -0.02) * t + 1.0) + vnoise(at * vec2(0.23, 0.21) + vec2(-0.025, -0.015) * t + 14.8));
	big = clamp((big - 0.2) / 0.6, 0.0, 1.0);
	st2 = strokes(wq * vec2(1.9, 2.0) + 40.0, t, 0.14, 5.0, at2);
	float f = big * 0.40 + st * 0.35 + st2 * 0.25;
	float aa = 0.004;
	vec3 deep = ramp * vec3(0.74, 0.88, 0.95);
	vec3 pale = mix(ramp, light_color.rgb, 0.55);
	vec3 wcol = mix(deep, ramp, smoothstep(0.38 - aa, 0.38 + aa, f));
	wcol = mix(wcol, pale, smoothstep(0.56 - aa, 0.56 + aa, f));
	wcol = mix(wcol, light_color.rgb, smoothstep(0.76 - aa, 0.76 + aa, f) * 0.7);
	pale_share = smoothstep(0.38, 0.76, f);
	// the evening sky lies on some strokes
	float pk = strokes(wq * vec2(0.45, 1.0) + 150.0, t, 0.08, 13.0, at3);
	float sky = step(0.90, pk * 0.8 + big * 0.2) * 0.75;
	wcol = mix(wcol, mix(sky_color.rgb, ramp, 0.35), sky);
	// the sun's path: lit strokes under the sun
	float gs = strokes(wq * vec2(1.25, 1.5) + 200.0, t, 0.35, 17.0, at3) * 0.7 + st2 * 0.3;
	float lit = gs - (1.0 - column * 0.62);
	vec3 lane = mix(sun_color.rgb, glint_color.rgb, step(0.25, lit));
	wcol = mix(wcol, lane, step(0.0, lit) * 0.9);
	pale_share = max(pale_share, max(sky, step(0.0, lit)));
	return wcol;
}

void fragment() {
	vec4 base = texture(TEXTURE, UV);
	float t = TIME * speed;
	float x = UV.x * tex_m.x;                 // metres along the beach
	float y = UV.y * tex_m.y;                 // metres under the walking line
	float sx = (SCREEN_UV.x - sun) * view_m;  // metres across the screen from under the sun
	float fall = fall_at(x);                  // metres the sand has dropped here
	// keep: 1 on the level beach; it eases to 0 at the shore, where the sand goes under the sea (the wave's edge is
	// at the sea's own level there); past the shore it is how far under the sea the sand is, and all the band is sea
	float keep = x < shore_x ? 1.0 - smoothstep(shore_x - bend_m, shore_x, x) : -(fall - sea_m) / max(sea_m, 0.001);
	float soft = clamp(keep, 0.2, 1.0);
	float column = exp(-(sx * sx) / ((2.4 + 0.5 * y) * (2.4 + 0.5 * y)));

	if (over > 0.0) {
		// the sea over the sand that has gone under it: the same strokes, and what swims under them shows through
		// (most between the strokes, least under the pale ones); it thins to nothing at the sea's own line
		float pale; vec2 wq; float st2;
		float out_sea = smoothstep(line + reach * 0.3, tex_m.y + 0.6, y);
		vec3 wcol = sea_at(x, y, t, out_sea, column, pale, wq, st2);
		wcol *= 0.985 + 0.03 * vnoise(vec2(x, y) * 37.0);
		float hide = sea_hide * mix(0.62, 1.0, pale) * smoothstep(-0.02, 0.14, y - sea_m);
		// the sheet's own opacity is 0 (its strip must not show when another material is put on it): only the
		// tint's colour is taken
		COLOR = vec4(wcol * tint_in.rgb, hide);
	} else {
	// two trains of waves, the second smaller and out of step; the water lies where either reaches
	float age_a; float pow_a; float age_b; float pow_b;
	float edge_a = wave_edge(x, t, period, 1.0, line, reach, keep, age_a, pow_a);
	float edge_b = wave_edge(x, t, period * 1.43, 2.0, line + 0.45, reach * 0.6, keep, age_b, pow_b);
	float wa = y - edge_a; float wb = y - edge_b;
	float w = max(wa, wb);                    // metres of water sheet seaward of the nearest edge

	// the sand: dry above, wet where the waves reach, glossy where the water has just left
	float high = sea_m + (line - sea_m) * keep + (cusps(x) - reach * 0.92) * soft + 0.10 * (vnoise(vec2(x * 1.7, y * 2.3)) - 0.5);
	float wet = smoothstep(high - 0.10, high + 0.22, y);
	float fresh = exp(-max(-w, 0.0) / 0.45);
	vec3 sand = base.rgb;
	vec3 damp = sand * vec3(0.76, 0.665, 0.685);
	vec3 col = mix(sand, damp, wet * (0.62 + 0.38 * fresh));
	col = mix(col, sky_color.rgb, wet * fresh * 0.26);
	col = mix(col, sun_color.rgb, wet * column * (0.10 + 0.22 * fresh));

	if (w > 0.0) {
		// the sheet thins to nothing at its edge; the sand's ripples show through it, then the sea takes over
		float sheet = smoothstep(0.0, 1.3, w);
		float sea = smoothstep(line + reach * 0.3, tex_m.y + 0.6, y);
		float pale; vec2 wq; float st2; vec2 at3;
		vec3 wcol = sea_at(x, y, t, sea, column, pale, wq, st2);
		// thin water shows the sand under it
		vec3 under = mix(col * vec3(0.86, 0.99, 1.02), shallow_color.rgb, 0.30 + 0.25 * smoothstep(0.0, 0.5, w));
		col = mix(under, wcol, sheet * (0.60 + 0.40 * sea));
		// lace: broken foam the wave leaves on the water behind its edge, thinning seaward
		float lace_n = vnoise(vec2(x * 1.9 + 0.3 * sin(y * 3.0 + t * 0.4), y * 5.5 - t * 0.35)) * 0.6 + vnoise(vec2(x * 4.3 - t * 0.1, y * 9.0 + 7.0)) * 0.4;
		float lace = smoothstep(0.60, 0.66, lace_n) * (1.0 - smoothstep(0.15, 1.25, w)) * smoothstep(0.02, 0.2, w);
		col = mix(col, mix(foam_color.rgb, shallow_color.rgb, 0.18), lace * 0.8);
		// where the sand has gone under the sea its bed still shows through the water under its line: plainly in
		// the shallows by the shore, less and less as the water over it deepens
		float under_sea = max(fall - sea_m, 0.0);
		float bed = (1.0 - smoothstep(0.0, 1.5, y - fall)) * smoothstep(0.05, 0.6, fall) * (1.0 - 0.75 * smoothstep(0.2, 2.6, under_sea));
		col = mix(col, mix(sand * vec3(0.80, 0.94, 0.97), shallow_color.rgb, 0.26), bed * 0.85);
		// flecks of foam ride the strokes near the edge
		float fl = strokes(wq * vec2(1.6, 3.0) + 77.0, t, 0.25, 9.0, at3);
		float flecks = step(0.955, fl) * (1.0 - smoothstep(0.3, 2.2, w)) * smoothstep(0.05, 0.4, w);
		col = mix(col, foam_color.rgb, flecks * 0.6);
	}

	// the foam: each wave's leading edge, thick and bright as it runs up, thin and broken as it slides back;
	// a second line trails behind it; and the breaker that comes in before the next wave
	float up_a = 1.0 - smoothstep(0.28, 0.95, age_a);
	float up_b = 1.0 - smoothstep(0.28, 0.95, age_b);
	vec4 fa = foam_at(x, wa, mix(1.0, 2.5, up_a) * pow_a, 0.013 * t);
	vec4 fb = foam_at(x + 13.0, wb, mix(0.8, 1.7, up_b) * pow_b, -0.009 * t);
	float la = fa.a * (0.45 + 0.55 * up_a);
	float lb = fb.a * (0.35 + 0.55 * up_b);
	vec4 ta = foam_at(x + 4.7, wa - 0.8, 0.9, -0.02 * t);
	float lt = ta.a * 0.45 * smoothstep(0.30, 0.55, age_a) * (1.0 - smoothstep(0.75, 1.0, age_a));
	float come = smoothstep(0.62, 0.80, age_a);
	float bar = sea_m + (line - sea_m) * keep + (reach + mix(2.3, 0.25, smoothstep(0.62, 1.0, age_a)) + cusps(x) * 0.6) * soft;
	vec4 fc = foam_at(x + 21.0, y - bar, 2.2, 0.03 * t);
	float lc = fc.a * come * 0.9;
	// the water's very edge is a thin bright line
	float ragged = 0.6 + 0.4 * step(0.35, vnoise(vec2(x * 5.0, t * 0.3)));
	float rim_a = smoothstep(0.0, 0.02, wa) * (1.0 - smoothstep(0.03, 0.08, wa)) * (0.30 + 0.45 * up_a) * ragged;
	float rim_b = smoothstep(0.0, 0.02, wb) * (1.0 - smoothstep(0.03, 0.07, wb)) * (0.20 + 0.35 * up_b) * ragged;
	vec3 fcol = mix(fa.rgb, foam_color.rgb, 0.25);
	col = mix(col, mix(ta.rgb, foam_color.rgb, 0.2), lt);
	col = mix(col, mix(fc.rgb, foam_color.rgb, 0.25), lc);
	col = mix(col, mix(fb.rgb, foam_color.rgb, 0.25), lb);
	col = mix(col, fcol, la);
	col = mix(col, foam_color.rgb, max(rim_a, rim_b));

	// the paper's tooth
	col *= 0.985 + 0.03 * vnoise(vec2(x, y) * 37.0);
	COLOR = vec4(col, base.a) * tint_in;
	}
}
";
}
