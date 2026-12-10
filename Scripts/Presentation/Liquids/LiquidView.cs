using Godot;
using Fableland.Data;
using Fableland.Liquids;

namespace Fableland.Presentation.Liquids;

/// <summary>
/// How a map's liquids are drawn (Liquids.gdd §6; the owner, 2026-12-10: "我觉得粒子模拟就挺好的 … 给粒子加上毛毛的边和
/// 拖尾，视觉上还是液体的感觉。然后粒子之间比较近的话就融合成一起"). It only reads <see cref="LiquidWorld"/>: presentation
/// never changes play.
///
/// The way of Where's My Water? and its kin (blur and threshold, "metaballs"): every particle is drawn as a soft
/// round blob, stretched behind it into a trail by its speed, ADDED into an offscreen picture of the map (one per
/// liquid); every pool is drawn into the same picture as a solid block with a soft top. A shader then reads that
/// picture: where the sum passes the liquid's threshold it is liquid (its colour, a deeper core, a gloss where the
/// surface faces up, its own glow, a drifting crust on a pool), and just under the threshold a fuzzy fringe of its
/// glow. Blobs near each other sum over the threshold between them, so they fuse; a stream melts into its pool.
/// Every number is the liquid's <c>look</c>.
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
    private static Shader _shader;

    private sealed class Layer
    {
        public int Liquid;
        public SubViewport Picture;
        public Painter Painter;
        public Sprite2D Surface;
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
        var material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = Code } };
        material.SetShaderParameter("body_color", new Color(look.Color));
        material.SetShaderParameter("deep_color", new Color(look.DeepColor));
        material.SetShaderParameter("glow_color", new Color(look.GlowColor));
        material.SetShaderParameter("threshold", look.ThresholdShare);
        material.SetShaderParameter("edge", look.EdgeShare);
        material.SetShaderParameter("fringe", look.FringeShare);
        material.SetShaderParameter("gloss", look.GlossShare);
        material.SetShaderParameter("glow", look.GlowShare);
        material.SetShaderParameter("crust", look.CrustShare);
        material.SetShaderParameter("flow", look.FlowMps);
        material.SetShaderParameter("wave", look.WaveM);
        material.SetShaderParameter("world_size", size);
        material.SetShaderParameter("texel", new Vector2(1f / texels.X, 1f / texels.Y));
        var surface = new Sprite2D
        {
            Name = "Surface_" + _world.IdOf(liquid),
            Texture = picture.GetTexture(),
            Centered = false,
            Scale = new Vector2(1f / PictureScale, 1f / PictureScale),
            TextureFilter = TextureFilterEnum.Linear,
            Material = material,
            Visible = false,
        };
        AddChild(surface);
        _layers.Add(new Layer { Liquid = liquid, Picture = picture, Painter = painter, Surface = surface });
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
        layer.Surface.Visible = drops || pools;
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
        private readonly LiquidWorld _world;
        private readonly int _liquid;
        private readonly Vector2[] _quad = new Vector2[4];
        private readonly Color[] _fade = { new(1f, 1f, 0f, 1f), new(1f, 1f, 0f, 1f), new(1f, 1f, 0f, 0f), new(1f, 1f, 0f, 0f) };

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
            float radius = Units.Px(look.BlobRadiusM);
            var square = new Rect2(-radius, -radius, radius * 2f, radius * 2f);
            var trail = new Color(1f, 0f, 0f, 0.75f);
            // The pools: a block of liquid up to the level, its top soft (it fuses with what falls into it).
            float soft = radius * 0.7f;
            for (int i = 0; i < _world.Basins.Count; i++)
            {
                LiquidWorld.Basin b = _world.Basins[i];
                if (b.Liquid != _liquid || b.Volume <= 0.01f) continue;
                float top = b.LevelY, x0 = b.Spec.X0, x1 = b.Spec.X1;
                DrawRect(new Rect2(x0, top, x1 - x0, b.Spec.BedY - top), new Color(1f, 1f, 0f, 1f));
                _quad[0] = new Vector2(x0, top);
                _quad[1] = new Vector2(x1, top);
                _quad[2] = new Vector2(x1, top - soft);
                _quad[3] = new Vector2(x0, top - soft);
                DrawPolygon(_quad, _fade);
            }
            // The particles: a round head and a trail behind it along its speed.
            System.ReadOnlySpan<LiquidDrop> drops = _world.Drops;
            for (int i = 0; i < drops.Length; i++)
            {
                LiquidDrop d = drops[i];
                if (d.Liquid != _liquid) continue;
                float speed = d.V.Length();
                float length = speed * look.TrailSec;
                if (length > radius * 0.25f)
                {
                    Vector2 back = d.V / speed;
                    DrawSetTransform(d.P - back * (length * 0.5f), back.Angle(), new Vector2(1f + length / (radius * 2f), 1f));
                    DrawTextureRect(blob, square, false, trail);
                    DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                }
                DrawTextureRect(blob, new Rect2(d.P.X - radius, d.P.Y - radius, radius * 2f, radius * 2f), false);
            }
        }
    }

    // The threshold pass. TEXTURE is the offscreen picture: red the summed blobs and pools, green "a pool here".
    private const string Code = @"
shader_type canvas_item;
uniform vec4 body_color : source_color;
uniform vec4 deep_color : source_color;
uniform vec4 glow_color : source_color;
uniform float threshold = 0.5;
uniform float edge = 0.12;
uniform float fringe = 0.55;
uniform float gloss = 0.5;
uniform float glow = 0.6;
uniform float crust = 0.4;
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
    float body = smoothstep(threshold - edge, threshold + edge, f);
    float halo = smoothstep(threshold * fringe, threshold, f) * (1.0 - body);
    float fx = texture(TEXTURE, uv + vec2(texel.x * 2.0, 0.0)).r - texture(TEXTURE, uv - vec2(texel.x * 2.0, 0.0)).r;
    float fy = texture(TEXTURE, uv + vec2(0.0, texel.y * 2.0)).r - texture(TEXTURE, uv - vec2(0.0, texel.y * 2.0)).r;
    vec3 n = normalize(vec3(-fx, -fy, 0.3));
    vec3 light = normalize(vec3(-0.35, -0.85, 0.55));
    float spec = pow(max(dot(n, light), 0.0), 14.0) * gloss * smoothstep(threshold, threshold + 0.2, f);
    float core = smoothstep(threshold + 0.15, 1.0, f);
    float c1 = noise(m * 0.9 + vec2(t * flow, t * flow * 0.4));
    float c2 = noise(m * 2.3 - vec2(t * flow * 1.7, 0.0));
    float crusted = crust * clamp(d.g, 0.0, 1.0) * smoothstep(0.42, 0.72, c1 * 0.6 + c2 * 0.4);
    vec3 col = mix(body_color.rgb, deep_color.rgb, core * 0.5);
    col = mix(col, deep_color.rgb * 0.5, crusted);
    col += glow_color.rgb * glow * 0.3 * (1.0 - crusted) * (0.55 + 0.45 * c2);
    col += vec3(spec);
    COLOR = vec4(mix(glow_color.rgb, col, body), max(body, halo * glow * 0.65));
}
";
}
