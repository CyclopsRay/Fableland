using Godot;
using Fableland.Data;

namespace Fableland.Presentation.Liquids;

/// <summary>
/// A fixed body of a liquid drawn with the shared surface (<see cref="LiquidSurface"/>; Liquids.gdd §7a): the look
/// of a soft volume a map lays as water, with no <c>LiquidWorld</c> behind it. One box (its walls, its level, its
/// bed) in the node's own space; its surface runs in waves, and a fighter or a foe that crosses it sends a ring out
/// (an area of its own watches for them: presentation only, nothing here changes play — what the water DOES is the
/// soft volume the map's physics built). Drawn in front of the fighters, as a pool is: a body wades INTO it.
/// </summary>
public partial class StillLiquid : Node2D
{
    /// <summary>Room over the level for waves and rings, and around the box for the liquid's light.</summary>
    private const float HeadroomM = 1f;

    private readonly Rect2 _box;
    private readonly string _liquid;
    private readonly bool _watch = true;
    private readonly System.Collections.Generic.List<Rect2> _more = new();
    private readonly LiquidSurface.State _state = new();
    private ShaderMaterial _body, _light;
    private Vector2 _at;            // where this node stands in the map when it is made ready
    private float _now;
    private static Texture2D _none;

    public StillLiquid() { }

    /// <summary><paramref name="box"/> in this node's space (px): its top is the liquid's level. Without
    /// <paramref name="watch"/> nothing is asked of the physics: the water before a ground face, where no body can be
    /// (MapCreation.gdd §1.3).</summary>
    public StillLiquid(string liquidId, Rect2 box, bool watch = true)
    {
        _liquid = liquidId;
        _box = box;
        _watch = watch;
        Name = "StillLiquid_" + liquidId;
        ZIndex = LiquidView.ZOrder;
    }

    /// <summary>One more box of the same body, at the same level (before the node is made ready): the water before
    /// a ground face beside a pool. The boxes are drawn in one pass, so where they meet nothing shows.</summary>
    public void Also(Rect2 box) => _more.Add(box);

    public string LiquidId => _liquid;
    public Rect2 Box => _box;
    /// <summary>Every box drawn: the body's own, then those it took in.</summary>
    public System.Collections.Generic.IReadOnlyList<Rect2> More => _more;
    public int Ripples => _state.RippleCount;

    public override void _Ready()
    {
        if (string.IsNullOrEmpty(_liquid) || _box.Size.X <= 0f || _box.Size.Y <= 0f) return;
        LiquidLookNumbers look;
        try { look = Balance.Load<LiquidNumbers>(LiquidNumbers.PathOf(_liquid)).Look; }
        catch (System.Exception e)
        {
            GD.PushError($"[StillLiquid] liquid '{_liquid}': {e.Message}");
            return;
        }
        float reach = Mathf.Max(Units.Px(HeadroomM), look.GlowShare >= GlowFrom ? Units.Px(look.GlowM) : 0f);
        Rect2 all = _box;
        foreach (Rect2 more in _more) all = all.Merge(more);
        Rect2 area = all.Grow(reach);
        var texel = new Vector2(1f / area.Size.X, 1f / area.Size.Y);
        // The waves run in the map's space, not the node's: two bodies side by side at one level (a sea and the
        // water before the quay beside it) are then one sheet, their waves meeting at the join. The place is read
        // once, here: a still liquid stands where its map put it (one that had to move would be made again).
        _at = GlobalPosition;
        if (look.GlowShare >= GlowFrom)
        {
            _light = LiquidSurface.GlowMaterial(look, area.Position + _at, area.Size, texel, 1f);
            AddChild(Pass("Glow", area, _light));
        }
        _body = LiquidSurface.BodyMaterial(look, area.Position + _at, area.Size, texel);
        AddChild(Pass("Surface", area, _body));
        _state.AddPool(_box.Position.X + _at.X, _box.End.X + _at.X, _box.Position.Y + _at.Y, _box.End.Y + _at.Y, surface: true);
        foreach (Rect2 more in _more)
            _state.AddPool(more.Position.X + _at.X, more.End.X + _at.X, more.Position.Y + _at.Y, more.End.Y + _at.Y, surface: true);
        _state.Apply(_body, _light, 0f);

        if (!_watch) return;
        // Who breaks the surface: every fighter and foe that enters or leaves the box.
        var watch = new Area2D { Name = "Watch", CollisionLayer = 0, CollisionMask = 0, Monitorable = false };
        watch.SetCollisionMaskValue(Units.LayerPlayer, true);
        watch.SetCollisionMaskValue(Units.LayerFoes, true);
        watch.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = _box.Size }, Position = _box.GetCenter() });
        watch.BodyEntered += body => Crossed(body, 1f);
        watch.BodyExited += body => Crossed(body, 0.7f);
        AddChild(watch);
    }

    /// <summary>A liquid casts light worth a pass of its own from this much <c>glowShare</c> (water's is a breath).</summary>
    public const float GlowFrom = 0.2f;

    private static Sprite2D Pass(string name, Rect2 area, ShaderMaterial material) => new()
    {
        Name = name,
        Texture = _none ??= Nothing(),
        Centered = false,
        Position = area.Position,
        Scale = area.Size,
        Material = material,
    };

    /// <summary>The particles' picture of a liquid that has no particles: one black texel.</summary>
    private static Texture2D Nothing()
    {
        var image = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        image.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f));
        return ImageTexture.CreateFromImage(image);
    }

    private void Crossed(Node2D body, float weight)
    {
        if (body is not CharacterBody2D mover || !IsInsideTree()) return;
        if (body is BaseFoe { FeelsTheMap: false }) return;         // the soul breaks no surface
        float strength = Mathf.Clamp(mover.Velocity.Length() / Units.Px(12f), 0.3f, 1f) * weight;
        _state.AddRipple(body.GlobalPosition.X, _box.Position.Y + _at.Y, _now, strength);
    }

    public override void _Process(double delta)
    {
        if (_body == null) return;
        _now += (float)delta;
        _state.Apply(_body, _light, _now);
    }
}
