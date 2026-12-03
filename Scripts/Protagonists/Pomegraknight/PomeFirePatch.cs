using Godot;
using Fableland.Data;

/// <summary>
/// The fire a burning Pome seed leaves where it lands on Ground or a Platform (v0.15, the
/// owner: "if she is burning, her seeds should also burn the ground"; Pomegraknight.gdd,
/// "Burning seeds burn the ground").
///
/// A low strip of fire, 2 × <c>halfWidthM</c> wide and <c>heightM</c> tall (statuses.firePatch in her
/// numeric file), standing on the surface point it was lit at (its node sits on the ground line).
/// For <c>lifetimeSec</c>, every <c>tickSec</c>, each body HOSTILE to the seed's side whose hit
/// circle touches the strip is set Burning for <c>burnSec</c> — the kit-level burn every fighter
/// and foe already has (a foe's 14 dps), refreshed, never added:
/// <c>SetBurning</c> keeps the longer timer, so two patches burn no faster than one. It never
/// touches its own side (CombatTargets.HostileTo), and it deals no hit of its own: the burn's
/// ticks are the damage, told by the victim's <c>status.burning</c> loop and <c>hurt.tick</c>.
///
/// A seed that lands on a live patch of the same owner and side renews it instead of lighting
/// another (<see cref="Ignite"/>, within <c>mergeM</c>); at most <c>maxLive</c> burn at once per owner — the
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

    // Its look: grown in, flickered, faded out (presentation, T60 §1).
    private const float FadeIn = 0.15f, FadeOut = 0.4f, FrameSeconds = 0.09f;
    // "On the same floor" for a renewal: a patch this far above or below a landing is another
    // floor's (engineering, T60 §1).
    private static readonly float SameFloorPx = Units.Px(0.5f);

    // Its numbers: statuses.firePatch of the file its seed was thrown from (v0.16), handed in by
    // Ignite; a patch lit with none reads Protagonists/Pomegraknight.
    private PomeFirePatchNumbers _n;
    private float HalfWidth => Units.Px(_n.HalfWidthM);
    private float Height => Units.Px(_n.HeightM);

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
    public static PomeFirePatch Ignite(PackedScene scene, Node parent, Vector2 at, CombatSide side, string cueOwner,
        PomeFirePatchNumbers numbers = null)
    {
        if (scene == null || parent == null || !parent.IsInsideTree()) return null;
        numbers ??= Balance.Load<PomegraknightNumbers>(PomegraknightNumbers.Path).Statuses.FirePatch;
        SceneTree tree = parent.GetTree();
        PomeFirePatch oldest = null;
        int live = 0;
        foreach (Node node in tree.GetNodesInGroup(Group))
        {
            if (node is not PomeFirePatch p || p._ended || p._n == null || p._side != side || p._cueOwner != cueOwner) continue;
            if (Mathf.Abs(p.GlobalPosition.X - at.X) <= Units.Px(p._n.MergeM) && Mathf.Abs(p.GlobalPosition.Y - at.Y) <= SameFloorPx)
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
        patch.Begin(side, cueOwner, numbers);
        if (oldest != null && live + 1 > numbers.MaxLive) oldest.End();
        return patch;
    }

    public override void _Ready()
    {
        AddToGroup(Group);
        _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
    }

    private void Begin(CombatSide side, string cueOwner, PomeFirePatchNumbers numbers)
    {
        _n = numbers;
        _side = side;
        _cueOwner = cueOwner;
        _life = _n.LifetimeSec;
        // The flames are drawn to the strip's real width (T60 §1: a picture that must match a
        // hitbox is derived from it): a frame of the sheet spans 2 × halfWidthM, and the height
        // keeps the picture's proportion.
        if (_sprite?.Texture != null)
            _baseScale = Vector2.One * (2f * HalfWidth / (_sprite.Texture.GetWidth() / (float)Mathf.Max(1, _sprite.Hframes)));
        _tick = 0f;                       // the first tick on the next frame
        Vector2 middle = GlobalPosition + new Vector2(0f, -Height * 0.5f);
        CueBus.EmitAt(_cueOwner, "s2.patch.lit", middle, this, _side, size: HalfWidth,
            ownerClass: CueOwners.Projectile, extents: new Vector2(HalfWidth, Height * 0.5f));
        CueBus.StartAt(_cueOwner, "s2.patch", this, middle, _side,
            size: HalfWidth, magnitude: _n.LifetimeSec, ownerClass: CueOwners.Projectile,
            extents: new Vector2(HalfWidth, Height * 0.5f));
    }

    /// <summary>Burn its whole lifetime again from now (a seed landed on it).</summary>
    public void Renew()
    {
        if (_ended || _n == null) return;
        _life = _n.LifetimeSec;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_ended || _n == null) return;
        float dt = (float)delta;
        _life -= dt;
        _tick -= dt;
        if (_tick <= 0f)
        {
            _tick += _n.TickSec;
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
            t.SetBurning(_n.BurnSec);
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
        if (_sprite == null || _n == null) return;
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
