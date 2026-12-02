using Godot;

/// <summary>
/// The fire a burning Pome seed leaves where it lands on Ground or a Platform (v0.15, the
/// owner: "if she is burning, her seeds should also burn the ground"; Pomegraknight.gdd,
/// "Burning seeds burn the ground").
///
/// A low strip of fire, <see cref="HalfWidth"/>·2 wide and <see cref="Height"/> tall, standing on
/// the surface point it was lit at (its node sits on the ground line). For
/// <see cref="Lifetime"/> s, every <see cref="TickInterval"/> s, each body HOSTILE to the seed's
/// side whose hit circle touches the strip is set Burning for <see cref="BurnSeconds"/> s — the
/// kit-level burn every fighter and foe already has (a foe's 14 dps), refreshed, never added:
/// <c>SetBurning</c> keeps the longer timer, so two patches burn no faster than one. It never
/// touches its own side (CombatTargets.HostileTo), and it deals no hit of its own: the burn's
/// ticks are the damage, told by the victim's <c>status.burning</c> loop and <c>hurt.tick</c>.
///
/// A seed that lands on a live patch of the same owner and side renews it instead of lighting
/// another (<see cref="Ignite"/>); at most <see cref="MaxLive"/> burn at once per owner — the
/// oldest goes out early. Cues: <c>s2.patch.lit</c> as it catches, then the loop <c>s2.patch</c>
/// (owner = the seed's owner, class <c>projectile</c>, extents = the strip's half-extents,
/// magnitude = its seconds).
///
/// Every field that changes is a plain field (<see cref="_life"/>, <see cref="_tick"/>), for the
/// rewind work (pixo-rewind) to record if it wants to.
/// </summary>
public partial class PomeFirePatch : Node2D
{
    public const string Group = "pome_fire_patch";

    [Export] public float HalfWidth = Units.Px(0.75f);    // 1.5 m wide
    [Export] public float Height = Units.Px(0.6f);        // the flames' reach above the ground
    [Export] public float Lifetime = 3f;
    [Export] public float TickInterval = 0.25f;
    [Export] public float BurnSeconds = 1.5f;             // left burning this long after stepping out
    [Export] public float MergeDistance = Units.Px(1f);   // a seed this close renews a patch instead
    [Export] public int MaxLive = 12;

    private const float FadeIn = 0.15f, FadeOut = 0.4f, FrameSeconds = 0.09f;

    private float _life;
    private float _tick;
    private float _age;
    private CombatSide _side = CombatSide.Player;
    private string _cueOwner = "pomegraknight";
    private bool _ended;
    private Sprite2D _sprite;

    /// <summary>How long this patch still burns, in seconds (checks read it).</summary>
    public float Remaining => _life;
    public CombatSide Side => _side;

    /// <summary>Light a patch at <paramref name="at"/> (a point on the ground line), or renew the
    /// live one of the same owner and side that it lands on. Returns the patch that burns there.</summary>
    public static PomeFirePatch Ignite(PackedScene scene, Node parent, Vector2 at, CombatSide side, string cueOwner)
    {
        if (scene == null || parent == null || !parent.IsInsideTree()) return null;
        SceneTree tree = parent.GetTree();
        PomeFirePatch oldest = null;
        int live = 0;
        foreach (Node node in tree.GetNodesInGroup(Group))
        {
            if (node is not PomeFirePatch p || p._ended || p._side != side || p._cueOwner != cueOwner) continue;
            if (Mathf.Abs(p.GlobalPosition.X - at.X) <= p.MergeDistance && Mathf.Abs(p.GlobalPosition.Y - at.Y) <= Units.Px(0.5f))
            {
                p.Renew();
                return p;
            }
            live++;
            if (oldest == null || p._life < oldest._life) oldest = p;
        }
        var patch = scene.Instantiate<PomeFirePatch>();
        parent.AddChild(patch);
        patch.GlobalPosition = at;
        patch.Begin(side, cueOwner);
        if (oldest != null && live + 1 > patch.MaxLive) oldest.End();
        return patch;
    }

    public override void _Ready()
    {
        AddToGroup(Group);
        _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
    }

    private void Begin(CombatSide side, string cueOwner)
    {
        _side = side;
        _cueOwner = cueOwner;
        _life = Lifetime;
        _tick = 0f;                       // the first tick on the next frame
        Vector2 middle = GlobalPosition + new Vector2(0f, -Height * 0.5f);
        CueBus.EmitAt(_cueOwner, "s2.patch.lit", middle, this, _side, size: HalfWidth,
            ownerClass: CueOwners.Projectile, extents: new Vector2(HalfWidth, Height * 0.5f));
        CueBus.StartAt(_cueOwner, "s2.patch", this, middle, _side,
            size: HalfWidth, magnitude: Lifetime, ownerClass: CueOwners.Projectile,
            extents: new Vector2(HalfWidth, Height * 0.5f));
    }

    /// <summary>Burn the full <see cref="Lifetime"/> again from now (a seed landed on it).</summary>
    public void Renew()
    {
        if (_ended) return;
        _life = Lifetime;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_ended) return;
        float dt = (float)delta;
        _life -= dt;
        _tick -= dt;
        if (_tick <= 0f)
        {
            _tick += TickInterval;
            Scorch();
        }
        if (_life <= 0f) End();
    }

    private void Scorch()
    {
        Vector2 o = GlobalPosition;
        float top = o.Y - Height;
        foreach (ICombatTarget t in CombatTargets.HostileTo(GetTree(), _side))
        {
            // The target's hit circle against the strip: nearest point of the box to its centre.
            Vector2 c = t.GlobalPosition;
            float nx = Mathf.Clamp(c.X, o.X - HalfWidth, o.X + HalfWidth);
            float ny = Mathf.Clamp(c.Y, top, o.Y);
            float r = t.HitRadius;
            if ((c - new Vector2(nx, ny)).LengthSquared() > r * r) continue;
            t.SetBurning(BurnSeconds);
        }
    }

    /// <summary>True when a hit circle at <paramref name="centre"/> with radius
    /// <paramref name="radius"/> stands in this patch, whatever its side (checks).</summary>
    public bool Touches(Vector2 centre, float radius)
    {
        Vector2 o = GlobalPosition;
        float nx = Mathf.Clamp(centre.X, o.X - HalfWidth, o.X + HalfWidth);
        float ny = Mathf.Clamp(centre.Y, o.Y - Height, o.Y);
        return (centre - new Vector2(nx, ny)).LengthSquared() <= radius * radius;
    }

    public override void _Process(double delta)
    {
        if (_sprite == null) return;
        _age += (float)delta;
        // Flicker through the four frames; grow in, then sink and fade over the last 0.4 s.
        _sprite.Frame = (int)(_age / FrameSeconds) % Mathf.Max(1, _sprite.Hframes);
        float grow = Mathf.Clamp(_age / FadeIn, 0f, 1f);
        float fade = Mathf.Clamp(_life / FadeOut, 0f, 1f);
        float k = Mathf.Min(grow, fade);
        _sprite.Scale = new Vector2(_baseScale.X, _baseScale.Y * (0.35f + 0.65f * k));
        _sprite.Modulate = new Color(1f, 1f, 1f, k);
    }

    private Vector2 _baseScale = Vector2.One;

    public override void _EnterTree()
    {
        var s = GetNodeOrNull<Sprite2D>("Sprite2D");
        if (s != null && _baseScale == Vector2.One) _baseScale = s.Scale;
    }

    private void End()
    {
        if (_ended) return;
        _ended = true;
        CueBus.StopAt(_cueOwner, "s2.patch", this, ownerClass: CueOwners.Projectile);
        QueueFree();
    }

    public override void _ExitTree()
    {
        // The arena ended (or the stage was freed) with the fire still burning: a loop is
        // always stopped by name.
        if (!_ended)
        {
            _ended = true;
            CueBus.StopAt(_cueOwner, "s2.patch", this, ownerClass: CueOwners.Projectile);
        }
    }
}
