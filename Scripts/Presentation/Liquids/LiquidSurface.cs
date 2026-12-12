using System.Collections.Generic;
using Godot;
using Fableland.Data;

namespace Fableland.Presentation.Liquids;

/// <summary>
/// The shared surface of every liquid (Liquids.gdd §7a, v0.20; the owner: "better soft volumn and background visual,
/// like water, swamp water, lava, acid"): ONE shader draws a liquid's stream and its pools, and a liquid's
/// <c>look</c> sets it — lava, water, swamp water and acid are the same code with other numbers.
///
/// • <b>A stream</b> is the particles' offscreen picture (<see cref="LiquidView"/>): where the summed blobs pass the
///   threshold it is liquid, coloured from its rim to its heart, with a fuzzy fringe.
/// • <b>A pool</b> is not in that picture: it is handed to the shader as a box (its walls, its level, its bed), so
///   its edges are exact and its surface can move. The surface runs in waves (<c>surfWaveM</c>, <c>surfWaveLenM</c>,
///   <c>surfWaveMps</c>), and where a body or a stream breaks it a ring runs out both ways (<c>rippleM</c>). Under
///   the surface lies the skin (its bright line, drifting plates of crust or foam), then the depth; a clear liquid
///   lets the map show through (<c>clearShare</c>), a net of light plays under its surface (<c>causticShare</c>),
///   and bubbles rise from its bed (<c>bubbleShare</c>).
/// • <b>The glow</b> (a second, added pass under the body) is the liquid's light on what is around it.
///
/// <see cref="LiquidView"/> feeds it a <see cref="Fableland.Liquids.LiquidWorld"/>'s basins and splashes;
/// <see cref="StillLiquid"/> feeds it one fixed box (a soft volume of water on a map). Presentation only.
/// </summary>
public static class LiquidSurface
{
    /// <summary>The most pools one liquid's pass draws, and the most rings it shows at once.</summary>
    public const int MaxPools = 12, MaxRipples = 8;
    /// <summary>How long a ring lives (the shader fades it out by then).</summary>
    public const float RippleLifeSec = 3f;

    private static Shader _body, _glow;

    public static Shader BodyShader => _body ??= new Shader { Code = Code };
    public static Shader GlowShader => _glow ??= new Shader { Code = GlowCode };

    /// <summary>The body pass for one liquid over a sprite that covers <paramref name="size"/> px from
    /// <paramref name="origin"/> (both in the space the pools are given in).</summary>
    public static ShaderMaterial BodyMaterial(LiquidLookNumbers look, Vector2 origin, Vector2 size, Vector2 texel)
    {
        var body = new ShaderMaterial { Shader = BodyShader, ResourceName = "liquid_body" };
        body.SetShaderParameter("body_color", new Color(look.Color));
        body.SetShaderParameter("edge_color", new Color(look.EdgeColor));
        body.SetShaderParameter("hot_color", new Color(look.HotColor));
        body.SetShaderParameter("core_color", new Color(look.CoreColor));
        body.SetShaderParameter("deep_color", new Color(look.DeepColor));
        body.SetShaderParameter("glow_color", new Color(look.GlowColor));
        body.SetShaderParameter("crust_color", new Color(look.CrustColor));
        body.SetShaderParameter("threshold", look.ThresholdShare);
        body.SetShaderParameter("edge", look.EdgeShare);
        body.SetShaderParameter("fringe", look.FringeShare);
        body.SetShaderParameter("gloss", look.GlossShare);
        body.SetShaderParameter("glow", look.GlowShare);
        body.SetShaderParameter("streak", look.StreakShare);
        body.SetShaderParameter("crust", look.CrustShare);
        body.SetShaderParameter("flow", look.FlowMps);
        body.SetShaderParameter("wave", look.WaveM);
        body.SetShaderParameter("clear", look.ClearShare);
        body.SetShaderParameter("caustic", look.CausticShare);
        body.SetShaderParameter("bubble", look.BubbleShare);
        body.SetShaderParameter("skin_px", Units.Px(look.SkinM));
        body.SetShaderParameter("surf_amp", Units.Px(look.SurfWaveM));
        body.SetShaderParameter("surf_len", Units.Px(look.SurfWaveLenM));
        body.SetShaderParameter("surf_speed", Units.Px(look.SurfWaveMps));
        body.SetShaderParameter("ripple_amp", Units.Px(look.RippleM));
        body.SetShaderParameter("world_size", size);
        body.SetShaderParameter("origin", origin);
        body.SetShaderParameter("texel", texel);
        return body;
    }

    /// <summary>The glow pass for one liquid (added, under the body).</summary>
    public static ShaderMaterial GlowMaterial(LiquidLookNumbers look, Vector2 origin, Vector2 size, Vector2 texel, float pictureScale)
    {
        var glow = new ShaderMaterial { Shader = GlowShader, ResourceName = "liquid_glow" };
        glow.SetShaderParameter("glow_color", new Color(look.GlowColor));
        glow.SetShaderParameter("glow", look.GlowShare);
        glow.SetShaderParameter("reach", Units.Px(look.GlowM) * pictureScale);
        glow.SetShaderParameter("reach_px", Units.Px(look.GlowM));
        glow.SetShaderParameter("world_size", size);
        glow.SetShaderParameter("origin", origin);
        glow.SetShaderParameter("texel", texel);
        return glow;
    }

    /// <summary>What a pass is told of the pools and the rings; it tells the materials only what changed.</summary>
    public sealed class State
    {
        private readonly float[] _pools = new float[MaxPools * 4], _surfaces = new float[MaxPools], _beds = new float[MaxPools];
        private readonly float[] _sentPools = new float[MaxPools * 4], _sentSurfaces = new float[MaxPools], _sentBeds = new float[MaxPools];
        private readonly float[] _ripples = new float[MaxRipples * 4];
        private int _poolCount, _sentPoolCount = -1, _rippleNext, _rippleLive;
        private bool _ripplesDirty = true;

        public int PoolCount => _poolCount;
        public int RippleCount => _rippleLive;

        public void ClearPools() => _poolCount = 0;

        /// <summary>A pool: its west and east walls, its level and its bed (px, the pass's space); <paramref name="surface"/>
        /// false for a pool under a full one (no surface of its own). A bed may slope: <paramref name="bed"/> is then its
        /// depth at the west wall and <paramref name="bedEast"/> at the east (a sea over a beach). False when the pass is full.</summary>
        public bool AddPool(float x0, float x1, float level, float bed, bool surface, float? bedEast = null)
        {
            if (_poolCount >= MaxPools) return false;
            int at = _poolCount * 4;
            _pools[at] = x0;
            _pools[at + 1] = x1;
            _pools[at + 2] = level;
            _pools[at + 3] = bed;
            _beds[_poolCount] = bedEast ?? bed;
            _surfaces[_poolCount++] = surface ? 1f : 0f;
            return true;
        }

        /// <summary>A ring from <paramref name="x"/> on the surface at <paramref name="level"/>, born at
        /// <paramref name="born"/> on the pass's clock, <paramref name="strength"/> 0..1. The oldest gives way.</summary>
        public void AddRipple(float x, float level, float born, float strength)
        {
            int at = _rippleNext * 4;
            _ripples[at] = x;
            _ripples[at + 1] = level;
            _ripples[at + 2] = born;
            _ripples[at + 3] = strength;
            _rippleNext = (_rippleNext + 1) % MaxRipples;
            if (_rippleLive < MaxRipples) _rippleLive++;
            _ripplesDirty = true;
        }

        /// <summary>Sends the clock, and the pools and rings if they changed, to the two passes (either may be null).</summary>
        public void Apply(ShaderMaterial body, ShaderMaterial glow, float now)
        {
            body?.SetShaderParameter("now", now);
            glow?.SetShaderParameter("now", now);
            bool pools = _poolCount != _sentPoolCount;
            for (int i = 0; !pools && i < _poolCount * 4; i++) pools = _pools[i] != _sentPools[i];
            for (int i = 0; !pools && i < _poolCount; i++) pools = _surfaces[i] != _sentSurfaces[i] || _beds[i] != _sentBeds[i];
            if (pools)
            {
                System.Array.Copy(_pools, _sentPools, _pools.Length);
                System.Array.Copy(_surfaces, _sentSurfaces, _surfaces.Length);
                System.Array.Copy(_beds, _sentBeds, _beds.Length);
                _sentPoolCount = _poolCount;
                body?.SetShaderParameter("pool_count", _poolCount);
                body?.SetShaderParameter("pools", _pools);
                body?.SetShaderParameter("surfaces", _surfaces);
                body?.SetShaderParameter("beds", _beds);
                glow?.SetShaderParameter("pool_count", _poolCount);
                glow?.SetShaderParameter("pools", _pools);
            }
            if (_ripplesDirty)
            {
                _ripplesDirty = false;
                body?.SetShaderParameter("ripple_count", _rippleLive);
                body?.SetShaderParameter("ripples", _ripples);
            }
        }
    }

    /// <summary>Both passes compile: a shader that fails declares no uniforms, and the headless renderer parses
    /// shaders (caveat v0.11.3), so a broken one fails a check instead of drawing nothing in play.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        foreach ((string name, string code, string[] needs) in new[]
                 {
                     ("body", Code, new[] { "pools", "surfaces", "beds", "ripples", "now", "clear", "caustic", "bubble", "surf_amp", "veil" }),
                     ("glow", GlowCode, new[] { "pools", "now", "reach_px" }),
                 })
        {
            var declared = new HashSet<string>();
            foreach (Variant uniform in new Shader { Code = code }.GetShaderUniformList())
                declared.Add(uniform.AsGodotDictionary()["name"].AsString());
            if (declared.Count == 0) failures.Add($"the liquid surface's {name} pass does not compile");
            else
                foreach (string need in needs)
                    if (!declared.Contains(need)) failures.Add($"the liquid surface's {name} pass has no '{need}'");
        }
        return failures;
    }

    // The glow pass, added: the liquid's light on what is around it — the particles' picture blurred out to `reach`
    // texels (three rings of twelve samples), and around every pool out to `reach_px`.
    private const string GlowCode = @"
shader_type canvas_item;
render_mode blend_add;
uniform vec4 glow_color : source_color;
uniform float glow = 0.7;
uniform float reach = 19.2;
uniform float reach_px = 128.0;
uniform vec2 texel = vec2(0.0015, 0.002);
uniform vec2 world_size = vec2(2688.0, 1920.0);
uniform vec2 origin = vec2(0.0, 0.0);
uniform float now = 0.0;
uniform int pool_count = 0;
uniform float pools[48];

void fragment() {
    float sum = 0.0;
    float weight = 0.0;
    for (int ring = 1; ring <= 3; ring++) {
        float r = reach * float(ring) / 3.0;
        float w = 1.0 - float(ring) * 0.22;
        for (int k = 0; k < 12; k++) {
            float a = float(k) * 0.5235988 + float(ring) * 0.2617994;
            sum += texture(TEXTURE, UV + vec2(cos(a), sin(a)) * r * texel).r * w;
            weight += w;
        }
    }
    float light = clamp(sum / weight, 0.0, 1.0);
    vec2 at = origin + UV * world_size;
    for (int i = 0; i < pool_count; i++) {
        vec2 lo = vec2(pools[i * 4], pools[i * 4 + 2]);
        vec2 hi = vec2(pools[i * 4 + 1], pools[i * 4 + 3]);
        float away = length(max(max(lo - at, at - hi), vec2(0.0)));
        light = max(light, 0.55 * (1.0 - smoothstep(0.0, reach_px, away)));
    }
    light *= 0.9 + 0.1 * sin(now * 2.3 + UV.x * 31.0 + UV.y * 17.0);
    COLOR = vec4(glow_color.rgb, light * glow * 0.85);
}
";

    // The body pass. TEXTURE is the particles' offscreen picture (red: the summed blobs); the pools are boxes.
    private const string Code = @"
shader_type canvas_item;
uniform vec4 body_color : source_color;
uniform vec4 edge_color : source_color;
uniform vec4 hot_color : source_color;
uniform vec4 core_color : source_color;
uniform vec4 deep_color : source_color;
uniform vec4 glow_color : source_color;
uniform vec4 crust_color : source_color;
uniform float threshold = 0.5;
uniform float edge = 0.12;
uniform float fringe = 0.55;
uniform float gloss = 0.8;
uniform float glow = 0.7;
uniform float streak = 0.35;
uniform float crust = 0.3;
uniform float flow = 0.35;
uniform float wave = 0.08;
uniform float clear = 0.0;          // how far one sees through it
uniform float caustic = 0.0;        // the net of light under a pool's surface
uniform float bubble = 0.0;         // how much of a pool's bed sends up bubbles
uniform float veil = 1.0;           // how much of a pool's body is drawn: 0 leaves its surface, its light and what rides on it
uniform float skin_px = 57.6;       // the depth of a pool's skin
uniform float surf_amp = 2.0;       // a pool's waves: height, length (px), speed (px/s)
uniform float surf_len = 200.0;
uniform float surf_speed = 30.0;
uniform float ripple_amp = 6.0;     // the height of a splash's ring at full strength (px)
uniform vec2 world_size = vec2(2688.0, 1920.0);
uniform vec2 origin = vec2(0.0, 0.0);
uniform vec2 texel = vec2(0.0015, 0.002);
uniform float now = 0.0;            // the pass's clock, seconds
uniform int pool_count = 0;
uniform float pools[48];            // per pool: west wall, east wall, level, bed (px)
uniform float beds[12];             // per pool: its bed at the east wall (the same as its bed, unless it slopes)
uniform float surfaces[12];         // per pool: 1 a surface of its own, 0 under a full pool
uniform int ripple_count = 0;
uniform float ripples[32];          // per ring: x, level, born (s), strength

float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float noise(vec2 p) {
    vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

// How far a pool's surface stands over its level at x (px, up is +): its own waves, and the rings of what broke it —
// a heave where it broke, then a packet of ripples running out both ways.
float lift_at(float x, float level, float t) {
    float k = 6.2832 / max(surf_len, 1.0);
    float l = surf_amp * (0.6 * sin(x * k - t * surf_speed * k) + 0.4 * sin(x * k * 1.73 + t * surf_speed * k * 1.31 + 1.7));
    for (int j = 0; j < ripple_count; j++) {
        float age = t - ripples[j * 4 + 2];
        if (age < 0.0 || age > 3.0 || abs(ripples[j * 4 + 1] - level) > 24.0) continue;
        float away = abs(x - ripples[j * 4]);
        float front = age * 230.0;
        float packet = exp(-pow((away - front) / 60.0, 2.0)) * exp(-age * 1.1);
        float heave = exp(-pow(away / 36.0, 2.0)) * exp(-age * 5.0);
        l += ripple_amp * ripples[j * 4 + 3] * (sin((away - front) * 0.085) * packet + heave * 1.2);
    }
    return l;
}

void fragment() {
    vec2 at = origin + UV * world_size;                    // px, the pools' space
    vec2 m = at / 64.0;                                    // metres, so the noise stays on the world
    float t = now;
    vec2 warp = vec2(noise(m * 1.4 + vec2(t * 0.9, 0.0)), noise(m * 1.4 + vec2(0.0, t * 0.8))) - 0.5;
    vec2 uv = UV + warp * (wave * 64.0 / world_size) * 2.0;
    float f = texture(TEXTURE, uv).r;

    // The pools: the one this pixel is in, how deep under its (moving) surface, and the fringe over a surface.
    float pool = 0.0;
    float depth = 0.0;
    float own = 0.0;
    float top = 0.0;
    float bed = 0.0;
    float level = 0.0;
    float mist = 0.0;
    for (int i = 0; i < pool_count; i++) {
        float x0 = pools[i * 4];
        float x1 = pools[i * 4 + 1];
        float lv = pools[i * 4 + 2];
        float b = mix(pools[i * 4 + 3], beds[i], clamp((at.x - x0) / max(x1 - x0, 1.0), 0.0, 1.0));     // a bed may slope
        if (at.x < x0 - 1.0 || at.x > x1 + 1.0 || at.y > b + 1.0 || at.y < lv - 64.0) continue;
        float l = surfaces[i] > 0.5 ? lift_at(at.x, lv, t) : 0.0;
        float d = at.y - (lv - l);
        float walls = smoothstep(x0 - 1.0, x0 + 1.0, at.x) * (1.0 - smoothstep(x1 - 1.0, x1 + 1.0, at.x));
        if (d < 0.0) mist = max(mist, surfaces[i] * walls * exp(d / 4.0));
        float inside = smoothstep(-1.2, 1.2, d) * walls * (1.0 - smoothstep(b - 0.5, b + 1.0, at.y));
        if (inside > pool) { pool = inside; depth = max(d, 0.0); own = surfaces[i]; top = lv - l; bed = b; level = lv; }
    }

    float stream_body = smoothstep(threshold - edge, threshold + edge, f);
    float body = max(stream_body, pool);
    float halo = max(smoothstep(threshold * fringe, threshold, f), mist * 0.8) * (1.0 - body);
    float fx = texture(TEXTURE, uv + vec2(texel.x * 2.0, 0.0)).r - texture(TEXTURE, uv - vec2(texel.x * 2.0, 0.0)).r;
    float fy = texture(TEXTURE, uv + vec2(0.0, texel.y * 2.0)).r - texture(TEXTURE, uv - vec2(0.0, texel.y * 2.0)).r;
    vec3 n = normalize(vec3(-fx, -fy, 0.25));
    vec3 light = normalize(vec3(-0.35, -0.85, 0.55));
    float spec = pow(max(dot(n, light), 0.0), 10.0) * gloss * smoothstep(threshold, threshold + 0.25, f) * (1.0 - pool);

    // A stream: its rim, its body, hot, and its heart where it is thick; streaked along its fall.
    float heat = smoothstep(threshold, 1.0, f);
    float s1 = noise(vec2(m.x * 3.5, m.y * 0.4 - t * flow * 5.0));
    float h = clamp(heat * 0.75 + (s1 - 0.5) * streak * 2.0, 0.0, 1.0);
    vec3 stream = mix(edge_color.rgb, body_color.rgb, smoothstep(0.0, 0.3, h));
    stream = mix(stream, hot_color.rgb, smoothstep(0.3, 0.7, h));
    stream = mix(stream, core_color.rgb, smoothstep(0.75, 1.0, h));

    // A pool: its depth streaked sideways and slowly moving; under its surface the skin with bright veins, the
    // surface itself a line of the core's colour; plates (cooled crust, foam, scum) drift on it, rimmed with light.
    float skin = own * clamp(1.0 - depth / max(skin_px, 1.0), 0.0, 1.0);
    float s2 = noise(vec2(m.x * 0.3 - t * flow, m.y * 3.0));
    float s3 = noise(vec2(m.x * 0.8 + t * flow * 0.7, m.y * 6.0));
    // (the streaks are the rim's colour in an opaque liquid — lava's red in its dark — and the body's in a clear one)
    vec3 streaks = mix(edge_color.rgb * 0.8, body_color.rgb, clamp(clear * 1.6, 0.0, 1.0));
    vec3 deeps = mix(deep_color.rgb, streaks, clamp(0.3 + (s2 - 0.5) * 2.0 * streak + (s3 - 0.5) * streak, 0.0, 1.0));
    float vein = smoothstep(0.42, 0.5, s3) * (1.0 - smoothstep(0.5, 0.58, s3));
    vec3 hot = mix(body_color.rgb, hot_color.rgb, smoothstep(0.35, 0.9, skin));
    float line = own * (1.0 - smoothstep(2.0, 4.5, depth));     // the surface: a line a few px thick, whatever the skin's depth
    hot = mix(hot, core_color.rgb, line);
    vec3 still = mix(deeps, hot, smoothstep(0.0, 0.85, skin));
    still = mix(still, hot_color.rgb, vein * skin * 0.6);
    float cells = noise(vec2(m.x * 0.7 + t * flow * 0.5, (at.y - top) / 64.0 * 1.8 + level / 64.0));
    float cut = 1.0 - crust * 0.5;
    float on_top = smoothstep(0.6, 0.9, skin);
    float plate = smoothstep(cut, cut + 0.03, cells) * on_top;
    float rim = (smoothstep(cut - 0.05, cut, cells) - smoothstep(cut, cut + 0.03, cells)) * on_top;
    still = mix(still, crust_color.rgb, plate);
    still = mix(still, core_color.rgb, rim * 0.8);
    float solid = max(line, max(plate, rim));              // what of a clear pool is never seen through

    // The net of light that plays under a clear pool's surface.
    if (caustic > 0.0 && pool > 0.0) {
        vec2 p = m * 1.9;
        float a = noise(p + vec2(t * 0.35, t * 0.22));
        float b2 = noise(p * 1.6 + vec2(-t * 0.28, t * 0.3) + 7.0);
        float net = pow(1.0 - abs(a - b2), 9.0) * caustic * (1.0 - smoothstep(0.0, skin_px * 3.5, depth));
        still = mix(still, core_color.rgb, net * 0.6);
        solid = max(solid, net * 0.7);
    }
    // Bubbles: each lane of the bed sends one up, swaying; it grows as it rises and is gone at the surface.
    if (bubble > 0.0 && pool > 0.0) {
        float lane = floor(at.x / 26.0);
        float h1 = hash(vec2(lane, 7.0));
        if (h1 < bubble) {
            float h2 = hash(vec2(lane, 13.0));
            float span = max(bed - top, 1.0);
            float rise = fract(t * (22.0 + 32.0 * h2) / max(span, 48.0) + h1 * 7.0);
            vec2 centre = vec2((lane + 0.5 + 0.22 * sin(t * (1.5 + h2) + h1 * 20.0)) * 26.0, bed - rise * span);
            float r = (2.0 + 4.0 * h2) * (0.6 + 0.6 * rise);
            float away = length(at - centre);
            float ring = smoothstep(r + 1.0, r, away) * (0.3 + 0.7 * smoothstep(r - 2.5, r, away)) * (1.0 - smoothstep(0.9, 1.0, rise));
            still = mix(still, core_color.rgb, ring * 0.8);
            solid = max(solid, ring * 0.8);
        }
    }
    // The light a wave's near slope catches, along the surface.
    if (own > 0.5 && depth < 10.0 && pool > 0.0) {
        float slope = (lift_at(at.x + 3.0, level, t) - lift_at(at.x - 3.0, level, t)) / 6.0;
        float facing = max(dot(normalize(vec3(-slope * 3.0, -1.0, 0.6)), light), 0.0);
        float glint = pow(facing, 24.0) * gloss * (1.0 - smoothstep(2.0, 9.0, depth));
        still += vec3(1.0, 0.97, 0.88) * glint * 0.7;
        solid = max(solid, glint);
    }

    vec3 col = mix(stream, still, pool);
    col += vec3(1.0, 0.95, 0.8) * spec;
    // How far one sees through it: a pool is clearest under its surface; a stream where it is thin.
    float seen = clear * (1.0 - 0.5 * smoothstep(0.0, skin_px * 4.0, depth)) * (1.0 - solid);
    float thin = clear * 0.45 * (1.0 - heat);
    float opaque = mix(1.0 - thin, mix(solid, 1.0 - seen, veil), pool);
    vec3 fringe_color = mix(edge_color.rgb, glow_color.rgb, 0.5);
    COLOR = vec4(mix(fringe_color, col, body), max(body * opaque, halo * glow * 0.7));
}
";
}
