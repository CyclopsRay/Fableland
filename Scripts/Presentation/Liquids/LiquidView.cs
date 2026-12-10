using Godot;
using Fableland.Data;
using Fableland.Liquids;

namespace Fableland.Presentation.Liquids;

/// <summary>
/// How a map's liquids are drawn (Liquids.gdd §7; the owner, 2026-12-10: "我觉得粒子模拟就挺好的 … 给粒子加上毛毛的边和
/// 拖尾，视觉上还是液体的感觉。然后粒子之间比较近的话就融合成一起"). It only reads <see cref="LiquidWorld"/>: presentation
/// never changes play.
///
/// The way of Where's My Water? and its kin (blur and threshold, "metaballs"). Every particle is drawn as a soft round
/// blob, stretched behind it into a trail by its speed (flattened when it runs along a floor), ADDED into an offscreen
/// picture of the map, one per liquid: red the liquid, green "a pool", blue a pool's hot skin under its surface. Every
/// pool is drawn into the same picture as a block up to its level with a soft top. Two passes read the picture:
/// • the glow (added): the liquid's light on what is around it, out to its <c>glowM</c>;
/// • the body: where the sum passes the liquid's threshold it is liquid. A stream is hot from its rim to the heart of a
///   thick one, streaked along its fall; a pool is deep and streaked sideways under a hot skin whose surface is a bright
///   line, with cooled plates drifting on it; a gloss where the surface faces the light; just under the threshold, a
///   fuzzy fringe. Blobs near each other sum over the threshold between them, so they fuse; a stream melts into its pool.
/// Every number and colour is the liquid's <c>look</c>.
/// </summary>
public partial class LiquidView : Node2D
{
    /// <summary>Texels of the offscreen picture per world px (a texel is 4 px, 1/16 m).</summary>
    public const float PictureScale = 0.25f;
    /// <summary>In front of the fighters: a body wades INTO a pool, and the stream falls over it.</summary>
    public const int ZOrder = 2;

    private readonly LiquidWorld _world;
    private readonly System.Collections.Generic.List<Layer> _layers = new();
    private static Texture2D _blob;
    private static Shader _shader, _glowShader;

    private sealed class Layer
    {
        public int Liquid;
        public SubViewport Picture;
        public Painter Painter;
        public Sprite2D Surface, Glow;
        public float LevelSum = float.NaN;
        public bool Drew;
    }

    public LiquidView() { }

    public LiquidView(LiquidWorld world)
    {
        _world = world;
        Name = "LiquidView";
        ZIndex = ZOrder;
    }

    public int Layers => _layers.Count;

    public override void _Process(double delta)
    {
        if (_world == null || !IsInstanceValid(_world)) return;
        while (_layers.Count < _world.LiquidCount) AddLayer(_layers.Count);
        for (int i = 0; i < _layers.Count; i++) Refresh(_layers[i]);
    }

    private void AddLayer(int liquid)
    {
        LiquidLookNumbers look = _world.NumbersOf(liquid).Look;
        Vector2 size = new(_world.Terrain.WidthPx, _world.Terrain.HeightPx);
        var texels = new Vector2I(Mathf.CeilToInt(size.X * PictureScale), Mathf.CeilToInt(size.Y * PictureScale));
        var texel = new Vector2(1f / texels.X, 1f / texels.Y);
        var picture = new SubViewport
        {
            Name = "Picture_" + _world.IdOf(liquid),
            Size = texels,
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Linear,
        };
        var painter = new Painter(_world, liquid)
        {
            Scale = new Vector2(PictureScale, PictureScale),
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        picture.AddChild(painter);
        AddChild(picture);

        var glow = new ShaderMaterial { Shader = _glowShader ??= new Shader { Code = GlowCode } };
        glow.SetShaderParameter("glow_color", new Color(look.GlowColor));
        glow.SetShaderParameter("glow", look.GlowShare);
        glow.SetShaderParameter("reach", look.GlowM * Units.PixelsPerMeter * PictureScale);
        glow.SetShaderParameter("texel", texel);

        var body = new ShaderMaterial { Shader = _shader ??= new Shader { Code = Code } };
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
        body.SetShaderParameter("world_size", size);
        body.SetShaderParameter("texel", texel);

        // The glow first, under the body: the light shows around the liquid, the liquid over it.
        Sprite2D Pass(string name, ShaderMaterial material)
        {
            var sprite = new Sprite2D
            {
                Name = name + "_" + _world.IdOf(liquid),
                Texture = picture.GetTexture(),
                Centered = false,
                Scale = new Vector2(1f / PictureScale, 1f / PictureScale),
                TextureFilter = TextureFilterEnum.Linear,
                Material = material,
                Visible = false,
            };
            AddChild(sprite);
            return sprite;
        }
        Sprite2D light = Pass("Glow", glow);
        Sprite2D surface = Pass("Surface", body);
        _layers.Add(new Layer { Liquid = liquid, Picture = picture, Painter = painter, Surface = surface, Glow = light });
    }

    private void Refresh(Layer layer)
    {
        // Redraw only while something of this liquid moves or a level changed (T40: no unconditional redraw).
        bool drops = false;
        System.ReadOnlySpan<LiquidDrop> all = _world.Drops;
        for (int i = 0; i < all.Length; i++) if (all[i].Liquid == layer.Liquid) { drops = true; break; }
        float levels = 0f;
        bool pools = false;
        for (int i = 0; i < _world.Basins.Count; i++)
        {
            LiquidWorld.Basin b = _world.Basins[i];
            if (b.Liquid != layer.Liquid) continue;
            levels += b.Volume;
            pools |= b.Volume > 0.01f;
        }
        bool changed = drops || levels != layer.LevelSum;
        layer.LevelSum = levels;
        layer.Surface.Visible = layer.Glow.Visible = drops || pools;
        if (changed || drops != layer.Drew) layer.Painter.QueueRedraw();
        layer.Drew = drops;
    }

    /// <summary>The soft round blob every particle is drawn with: (1 − r²)² from its middle to its edge.</summary>
    internal static Texture2D Blob()
    {
        if (_blob != null) return _blob;
        var gradient = new Gradient();
        gradient.SetOffset(0, 0f);
        gradient.SetColor(0, new Color(1f, 0f, 0f, 1f));
        gradient.SetOffset(1, 1f);
        gradient.SetColor(1, new Color(1f, 0f, 0f, 0f));
        for (int k = 1; k <= 3; k++)
        {
            float r = k * 0.25f, a = (1f - r * r) * (1f - r * r);
            gradient.AddPoint(r, new Color(1f, 0f, 0f, a));
        }
        _blob = new GradientTexture2D
        {
            Gradient = gradient, Width = 64, Height = 64,
            Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
        };
        return _blob;
    }

    /// <summary>Draws one liquid's particles and pools into its offscreen picture, added together.</summary>
    private sealed partial class Painter : Node2D
    {
        private static readonly Color PoolBlock = new(1f, 1f, 0f, 1f);
        private readonly LiquidWorld _world;
        private readonly int _liquid;
        private readonly Vector2[] _quad = new Vector2[4];
        private readonly Color[] _fade = { new(1f, 1f, 1f, 1f), new(1f, 1f, 1f, 1f), new(1f, 1f, 1f, 0f), new(1f, 1f, 1f, 0f) };
        private readonly Color[] _skin = { new(0f, 0f, 1f, 1f), new(0f, 0f, 1f, 1f), new(0f, 0f, 0f, 1f), new(0f, 0f, 0f, 1f) };

        public Painter() { }

        public Painter(LiquidWorld world, int liquid)
        {
            _world = world;
            _liquid = liquid;
        }

        public override void _Draw()
        {
            if (_world == null || !IsInstanceValid(_world)) return;
            LiquidLookNumbers look = _world.NumbersOf(_liquid).Look;
            Texture2D blob = Blob();
            float radius = Units.Px(look.BlobRadiusM), skin = Units.Px(look.SkinM), soft = radius * 0.7f;
            var square = new Rect2(-radius, -radius, radius * 2f, radius * 2f);
            var trail = new Color(1f, 0f, 0f, 0.8f);
            // The pools: a block of liquid up to the level; under a surface of its own a hot skin (blue, fading with
            // depth), and over it a soft top that fuses with what falls in. A pool under another full one has no
            // surface of its own.
            for (int i = 0; i < _world.Basins.Count; i++)
            {
                LiquidWorld.Basin b = _world.Basins[i];
                if (b.Liquid != _liquid || b.Volume <= 0.01f) continue;
                float top = b.LevelY, x0 = b.Spec.X0, x1 = b.Spec.X1;
                DrawRect(new Rect2(x0, top, x1 - x0, b.Spec.BedY - top), PoolBlock);
                if (b.CoveredBy >= 0 && _world.Basins[b.CoveredBy].Volume > 0.01f) continue;
                Quad(x0, x1, top, top + skin);
                DrawPolygon(_quad, _skin);
                Quad(x0, x1, top, top - soft);
                DrawPolygon(_quad, _fade);
            }
            // The particles: a round head and a trail behind it along its speed; a sheet running along a floor flat.
            System.ReadOnlySpan<LiquidDrop> drops = _world.Drops;
            for (int i = 0; i < drops.Length; i++)
            {
                LiquidDrop d = drops[i];
                if (d.Liquid != _liquid) continue;
                float flat = d.Ground && d.Run != 0 ? look.FlatShare : 1f;
                float speed = d.V.Length();
                float length = speed * look.TrailSec;
                if (length > radius * 0.25f)
                {
                    Vector2 back = d.V / speed;
                    DrawSetTransform(d.P - back * (length * 0.5f), back.Angle(), new Vector2(1f + length / (radius * 2f), flat));
                    DrawTextureRect(blob, square, false, trail);
                }
                DrawSetTransform(d.P, 0f, new Vector2(1f, flat));
                DrawTextureRect(blob, square, false);
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        /// <summary>The quad from <paramref name="y0"/> (its first two corners) to <paramref name="y1"/>, x0 to x1.</summary>
        private void Quad(float x0, float x1, float y0, float y1)
        {
            _quad[0] = new Vector2(x0, y0);
            _quad[1] = new Vector2(x1, y0);
            _quad[2] = new Vector2(x1, y1);
            _quad[3] = new Vector2(x0, y1);
        }
    }

    // The glow pass, added: the liquid's light on what is around it — its picture's red blurred out to `reach` texels
    // (three rings of twelve samples).
    private const string GlowCode = @"
shader_type canvas_item;
render_mode blend_add;
uniform vec4 glow_color : source_color;
uniform float glow = 0.7;
uniform float reach = 19.2;
uniform vec2 texel = vec2(0.0015, 0.002);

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
    light *= 0.9 + 0.1 * sin(TIME * 2.3 + UV.x * 31.0 + UV.y * 17.0);
    COLOR = vec4(glow_color.rgb, light * glow * 0.85);
}
";

    // The body pass. TEXTURE is the offscreen picture: red the summed blobs and pools, green a pool, blue a pool's skin.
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
uniform vec2 world_size = vec2(2688.0, 1920.0);
uniform vec2 texel = vec2(0.0015, 0.002);

float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float noise(vec2 p) {
    vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void fragment() {
    vec2 m = UV * world_size / 64.0;                       // metres, so the noise stays on the world
    float t = TIME;
    vec2 warp = vec2(noise(m * 1.4 + vec2(t * 0.9, 0.0)), noise(m * 1.4 + vec2(0.0, t * 0.8))) - 0.5;
    vec2 uv = UV + warp * (wave * 64.0 / world_size) * 2.0;
    vec4 d = texture(TEXTURE, uv);
    float f = d.r;
    float pool = clamp(d.g, 0.0, 1.0);
    float skin = clamp(d.b, 0.0, 1.0);
    float body = smoothstep(threshold - edge, threshold + edge, f);
    float halo = smoothstep(threshold * fringe, threshold, f) * (1.0 - body);
    float fx = texture(TEXTURE, uv + vec2(texel.x * 2.0, 0.0)).r - texture(TEXTURE, uv - vec2(texel.x * 2.0, 0.0)).r;
    float fy = texture(TEXTURE, uv + vec2(0.0, texel.y * 2.0)).r - texture(TEXTURE, uv - vec2(0.0, texel.y * 2.0)).r;
    vec3 n = normalize(vec3(-fx, -fy, 0.25));
    vec3 light = normalize(vec3(-0.35, -0.85, 0.55));
    float spec = pow(max(dot(n, light), 0.0), 10.0) * gloss * smoothstep(threshold, threshold + 0.25, f);

    // A stream: red at its rim, orange, yellow, white-hot at the heart of a thick one; streaked along its fall.
    float heat = smoothstep(threshold, 1.0, f);
    float s1 = noise(vec2(m.x * 3.5, m.y * 0.4 - t * flow * 5.0));
    float h = clamp(heat * 0.75 + (s1 - 0.5) * streak * 2.0, 0.0, 1.0);
    vec3 stream = mix(edge_color.rgb, body_color.rgb, smoothstep(0.0, 0.3, h));
    stream = mix(stream, hot_color.rgb, smoothstep(0.3, 0.7, h));
    stream = mix(stream, core_color.rgb, smoothstep(0.75, 1.0, h));

    // A pool: its depth streaked sideways and slowly moving; under its surface a hot skin with bright veins, the
    // surface itself a line of the core's colour; cooled plates drift on it, rimmed with light.
    float s2 = noise(vec2(m.x * 0.3 - t * flow, m.y * 3.0));
    float s3 = noise(vec2(m.x * 0.8 + t * flow * 0.7, m.y * 6.0));
    vec3 depth = mix(deep_color.rgb, edge_color.rgb * 0.8, clamp(0.3 + (s2 - 0.5) * 2.0 * streak + (s3 - 0.5) * streak, 0.0, 1.0));
    float vein = smoothstep(0.42, 0.5, s3) * (1.0 - smoothstep(0.5, 0.58, s3));
    vec3 hot = mix(body_color.rgb, hot_color.rgb, smoothstep(0.35, 0.9, skin));
    hot = mix(hot, core_color.rgb, smoothstep(0.93, 1.0, skin));
    vec3 still = mix(depth, hot, smoothstep(0.0, 0.85, skin));
    still = mix(still, hot_color.rgb, vein * skin * 0.6);
    float cells = noise(m * vec2(0.7, 1.8) + vec2(t * flow * 0.5, 0.0));
    float cut = 1.0 - crust * 0.5;
    float onTop = smoothstep(0.6, 0.9, skin);
    float plate = smoothstep(cut, cut + 0.03, cells) * onTop;
    float rim = (smoothstep(cut - 0.05, cut, cells) - smoothstep(cut, cut + 0.03, cells)) * onTop;
    still = mix(still, crust_color.rgb, plate);
    still = mix(still, core_color.rgb, rim * 0.8);

    vec3 col = mix(stream, still, pool);
    col += vec3(1.0, 0.95, 0.8) * spec;
    vec3 fringe_color = mix(edge_color.rgb, glow_color.rgb, 0.5);
    COLOR = vec4(mix(fringe_color, col, body), max(body, halo * glow * 0.7));
}
";
}
