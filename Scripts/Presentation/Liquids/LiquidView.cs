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
/// picture of the map, one per liquid. Two passes read it (<see cref="LiquidSurface"/>, the surface every liquid
/// shares since v0.20): the glow, the liquid's light on what is around it; and the body, where the summed blobs pass
/// the liquid's threshold. Blobs near each other sum over the threshold between them, so they fuse.
///
/// A pool is not in the picture: its box (walls, level, bed) is handed to the passes, so its surface can run in waves
/// and a splash (<see cref="LiquidWorld.SplashAt"/>: a body crossing it, a stream falling into it) sends a ring over
/// it. A stream melts into its pool because both are liquid where they meet. Every number and colour is the liquid's
/// <c>look</c>.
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
    private float _now;
    private long _splashesSeen;

    private sealed class Layer
    {
        public int Liquid;
        public SubViewport Picture;
        public Painter Painter;
        public Sprite2D Surface, Glow;
        public ShaderMaterial Body, Light;
        public readonly LiquidSurface.State State = new();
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

    /// <summary>The pools and the live rings the liquid <paramref name="liquid"/>'s pass was told of (for checks).</summary>
    public (int Pools, int Ripples) Told(int liquid) =>
        liquid >= 0 && liquid < _layers.Count ? (_layers[liquid].State.PoolCount, _layers[liquid].State.RippleCount) : (0, 0);

    public override void _Process(double delta)
    {
        if (_world == null || !IsInstanceValid(_world)) return;
        _now += (float)delta;
        while (_layers.Count < _world.LiquidCount) AddLayer(_layers.Count);
        // Splashes since the last frame: a ring on the pool's surface, on this view's clock.
        long first = System.Math.Max(_splashesSeen, _world.SplashCount - LiquidWorld.SplashRing);
        for (long i = first; i < _world.SplashCount; i++)
        {
            LiquidSplash splash = _world.SplashAt(i);
            if (splash.Basin < 0 || splash.Basin >= _world.Basins.Count) continue;
            LiquidWorld.Basin basin = _world.Basins[splash.Basin];
            if (basin.Liquid < _layers.Count)
                _layers[basin.Liquid].State.AddRipple(splash.X, basin.LevelY, _now - (float)(_world.Clock - splash.At), splash.Strength);
        }
        _splashesSeen = _world.SplashCount;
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

        ShaderMaterial glow = LiquidSurface.GlowMaterial(look, Vector2.Zero, size, texel, PictureScale);
        ShaderMaterial body = LiquidSurface.BodyMaterial(look, Vector2.Zero, size, texel);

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
        _layers.Add(new Layer { Liquid = liquid, Picture = picture, Painter = painter, Surface = surface, Glow = light, Body = body, Light = glow });
    }

    private void Refresh(Layer layer)
    {
        // The picture is redrawn only while particles of this liquid move (T40: no unconditional redraw).
        bool drops = false;
        System.ReadOnlySpan<LiquidDrop> all = _world.Drops;
        for (int i = 0; i < all.Length; i++) if (all[i].Liquid == layer.Liquid) { drops = true; break; }
        // The pools: every basin of this liquid that holds some. A pool under a full one has no surface of its own.
        layer.State.ClearPools();
        for (int i = 0; i < _world.Basins.Count; i++)
        {
            LiquidWorld.Basin b = _world.Basins[i];
            if (b.Liquid != layer.Liquid || b.Volume <= 0.01f) continue;
            bool surface = !(b.CoveredBy >= 0 && _world.Basins[b.CoveredBy].Volume > 0.01f);
            layer.State.AddPool(b.Spec.X0, b.Spec.X1, b.LevelY, b.Spec.BedY, surface);
        }
        bool pools = layer.State.PoolCount > 0;
        layer.Surface.Visible = layer.Glow.Visible = drops || pools;
        if (drops || layer.Drew) layer.Painter.QueueRedraw();
        layer.Drew = drops;
        if (drops || pools) layer.State.Apply(layer.Body, layer.Light, _now);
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

    /// <summary>Draws one liquid's particles into its offscreen picture, added together.</summary>
    private sealed partial class Painter : Node2D
    {
        private readonly LiquidWorld _world;
        private readonly int _liquid;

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
            var trail = new Color(1f, 0f, 0f, 0.8f);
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
    }
}
