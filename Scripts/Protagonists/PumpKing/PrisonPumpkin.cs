using Godot;

/// <summary>
/// One pumpkin of PumpKing's Black Prison (<c>Docs/PumpKing.gdd</c>). It grows on the prison's
/// vines for <see cref="BlackPrison.PumpkinGrowSeconds"/> — harmless, a tell — and is then flung
/// outward. In flight it falls under its thrower's share of gravity and bursts on the first body
/// of the other side it touches (its damage, no shove: a prisoner stays in the prison) or on the
/// ground, or after <see cref="LifetimeSeconds"/>. It outlives the prison that grew it.
///
/// Hits are tested by distance against <see cref="CombatTargets.HostileTo"/>, like the head's
/// blast, so it needs no collision layers and fights for whichever side grew it. Its look (v0.15):
/// a small jack-o'-lantern of his own — his head's first still — spinning as it flies; its vine
/// and its split are still drawn in code. TODO(art): the prison's own pumpkins (PumpKing.gdd).
///
/// The same pumpkin grows on a haunted vine (KingdomOfHorror.gdd §6): the vine hands it its own
/// grow time (the ripening), may aim it when it ripens (<see cref="AimOnRipe"/>), keeps its ground
/// test off its own body (<see cref="IgnoreSolids"/>) and takes it back unripe when it is cut down
/// (<see cref="Wither"/>). The prison sets none of these, so his ultimate plays as it always did.
/// </summary>
public partial class PrisonPumpkin : Node2D
{
    /// <summary>The protagonist's (v0.16: his file's <c>ult.pumpkins.lifetimeSec</c>), for code with
    /// no pumpkin at hand; a pumpkin is handed its prison's at <see cref="Init"/>.</summary>
    public static float LifetimeSeconds => Fableland.Data.PumpKingNumbers.Protagonist.Ult.Pumpkins.LifetimeSec;
    private float _lifetime;

    public float Radius { get; private set; }
    public float Damage { get; private set; }
    public bool Growing => _begun && _grow > 0f && !_done;
    public bool Flying => _begun && _grow <= 0f && !_done;
    /// <summary>It has burst — on a body or on the ground.</summary>
    public bool Done => _done;
    /// <summary>What it dealt when it burst on a body (0 on the ground).</summary>
    public float Dealt { get; private set; }

    private Vector2 _velocity;
    private float _grow;
    private float _growFor;
    private float _age;
    private float _fade;
    private float _spin;
    private float _gravityScale = 1f;
    private CombatSide _side;
    private string _cueOwner = "pumpking";
    private string _cueClass = CueOwners.Fighter;
    private Node2D _thrower;
    private bool _begun;
    private bool _done;
    private bool _launched;

    /// <summary>Called once, as it ripens: given the launch it was grown with, returns the one it
    /// flies with (a haunted vine's Aim, KingdomOfHorror.gdd §5.5). Null: it flies as grown.</summary>
    public System.Func<Vector2, Vector2> AimOnRipe { get; set; }

    /// <summary>Bodies its ground test ignores — the vine it grew on, so it can leave it. Null: none.</summary>
    public Godot.Collections.Array<Rid> IgnoreSolids { get; set; }

    private const float FadeSeconds = 0.25f;

    /// <summary>Call right after AddChild, with GlobalPosition set where it grows.</summary>
    public void Init(Vector2 launch, float radius, float damage, float growSeconds, CombatSide side,
        string cueOwner, string cueClass, Node2D thrower, float gravityScale, float size01, float lifetimeSec = -1f)
    {
        _lifetime = lifetimeSec >= 0f ? lifetimeSec : LifetimeSeconds;
        _velocity = launch;
        Radius = radius;
        Damage = damage;
        _grow = _growFor = Mathf.Max(0f, growSeconds);
        _side = side;
        _cueOwner = cueOwner;
        _cueClass = cueClass;
        _thrower = thrower;
        _gravityScale = gravityScale;
        _spin = (launch.X >= 0f ? 1f : -1f) * Mathf.Lerp(9f, 5f, size01);   // small ones spin faster
        _begun = true;
        QueueRedraw();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_begun) return;
        float dt = (float)delta;

        if (_done)
        {
            _fade -= dt;
            Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_fade / FadeSeconds, 0f, 1f));
            if (_fade <= 0f) QueueFree();
            return;
        }

        if (_grow > 0f)
        {
            _grow -= dt;
            QueueRedraw();
            if (_grow > 0f) return;
        }
        if (!_launched)
        {
            _launched = true;
            if (AimOnRipe != null)
            {
                _velocity = AimOnRipe(_velocity);
                _spin = (_velocity.X >= 0f ? 1f : -1f) * Mathf.Abs(_spin);
            }
        }

        _age += dt;
        if (_age >= _lifetime) { Burst(); return; }

        _velocity.Y += Units.Gravity * _gravityScale * dt;
        Vector2 from = GlobalPosition;
        Vector2 to = from + _velocity * dt;
        GlobalPosition = to;
        Rotation += _spin * dt;

        if (TryStrike()) return;
        if (HitsGround(from, to, out Vector2 at))
        {
            GlobalPosition = at;
            Burst();
        }
    }

    /// <summary>Touching a body it fights: its damage, credited to the thrower, and it bursts.</summary>
    private bool TryStrike()
    {
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), _side))
        {
            if (target.CurrentHp <= 0f) continue;
            if (target.GlobalPosition.DistanceTo(GlobalPosition) - target.HitRadius > Radius) continue;
            Node2D thrower = _thrower != null && IsInstanceValid(_thrower) ? _thrower : null;
            Dealt = target.TakeHit(new HitInfo(Damage, Vector2.Zero).FromRanged(_cueOwner, "ult.pumpkin", thrower),
                GlobalPosition);
            if (Dealt > 0f && thrower is CharacterController body) body.ReportDamageDealt(Dealt);
            Finish();
            return true;
        }
        return false;
    }

    /// <summary>The ground (and a platform it falls onto) stops it.</summary>
    private bool HitsGround(Vector2 from, Vector2 to, out Vector2 at)
    {
        at = to;
        PhysicsDirectSpaceState2D space = GetWorld2D()?.DirectSpaceState;
        if (space == null) return false;
        uint mask = 1u << (Units.LayerGround - 1);
        if (_velocity.Y > 0f) mask |= 1u << (Units.LayerPlatform - 1);
        var query = PhysicsRayQueryParameters2D.Create(from, to + (to - from).Normalized() * Radius, mask);
        if (IgnoreSolids != null) query.Exclude = IgnoreSolids;
        Godot.Collections.Dictionary hit = space.IntersectRay(query);
        if (hit.Count == 0) return false;
        at = (Vector2)hit["position"];
        return true;
    }

    /// <summary>On the ground or at the end of its flight: it splits, harming nobody.</summary>
    private void Burst()
    {
        CueBus.EmitAt(_cueOwner, "ult.pumpkin.splat", GlobalPosition, null, _side, size: Radius,
            direction: _velocity.Normalized(), ownerClass: _cueClass);
        Finish();
    }

    /// <summary>Taken off its vine while still growing (the vine was cut down, KingdomOfHorror.gdd
    /// §5.4): it never fires, harms nobody and raises nothing. A pumpkin already flying flies on.</summary>
    public void Wither()
    {
        if (!Growing) return;
        _done = true;
        QueueFree();
    }

    private void Finish()
    {
        _done = true;
        _fade = FadeSeconds;
        _velocity = Vector2.Zero;
        QueueRedraw();
    }

    // ── Its look (v0.15): his head's first still, small; the rest placeholder (TODO(art)) ──
    /// <summary>His head's stage-0 still (<c>PumpKing.NeckRegions[0]</c>) — a pumpkin of his.</summary>
    private static Texture2D _headArt;
    private static readonly Rect2 HeadRegion = new(26f, 18f, 152f, 172f);
    /// <summary>Where the round of the pumpkin sits in that still, as shares of it: its leaves
    /// crown the top, so the body's centre is below the region's.</summary>
    private const float BodyCentreShareY = 0.58f;
    private static readonly Color Rind = new("#D8323A");
    private static readonly Color RindDeep = new("#7A161C");
    private static readonly Color Stem = new("#3F6FD8");
    private static readonly Color Glow = new("#FFD23F");

    public override void _Draw()
    {
        if (!_begun) return;
        float grown = _growFor > 0f ? Mathf.Clamp(1f - _grow / _growFor, 0f, 1f) : 1f;
        float r = Radius * Mathf.Lerp(0.2f, 1f, grown);
        if (_done)
        {
            // Split: two halves and the light inside.
            DrawCircle(new Vector2(-r * 0.6f, 0f), r * 0.6f, RindDeep);
            DrawCircle(new Vector2(r * 0.6f, 0f), r * 0.6f, RindDeep);
            DrawCircle(Vector2.Zero, r * 0.45f, new Color(Glow, 0.8f));
            return;
        }
        if (Growing) DrawLine(new Vector2(0f, -r), new Vector2(0f, -r - Units.Px(0.6f)), Stem, Units.ViewPx(2f));   // the vine it hangs from
        _headArt ??= GD.Load<Texture2D>("res://Assets/Sprites/Protagonists/PumpKing/Pump_head/pump_head_static_final.png");
        if (_headArt != null)
        {
            // As wide as the pumpkin is (its hit radius), centred on its round, turning with the node.
            float scale = 2f * r / HeadRegion.Size.X;
            Vector2 size = HeadRegion.Size * scale;
            DrawTextureRectRegion(_headArt, new Rect2(new Vector2(-size.X * 0.5f, -size.Y * BodyCentreShareY), size), HeadRegion);
            return;
        }
        DrawCircle(Vector2.Zero, r, Rind);
        DrawArc(Vector2.Zero, r * 0.55f, -1.2f, 1.2f, 8, RindDeep, Units.ViewPx(1.5f));
        DrawArc(Vector2.Zero, r * 0.55f, Mathf.Pi - 1.2f, Mathf.Pi + 1.2f, 8, RindDeep, Units.ViewPx(1.5f));
        DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 20, Colors.Black, Units.ViewPx(1.5f));
        DrawLine(new Vector2(0f, -r), new Vector2(r * 0.2f, -r * 1.35f), Stem, Units.ViewPx(2.5f));
        DrawColoredPolygon(new[] { new Vector2(-r * 0.35f, -r * 0.1f), new Vector2(-r * 0.1f, -r * 0.1f), new Vector2(-r * 0.22f, -r * 0.35f) }, Glow);
        DrawColoredPolygon(new[] { new Vector2(r * 0.1f, -r * 0.1f), new Vector2(r * 0.35f, -r * 0.1f), new Vector2(r * 0.22f, -r * 0.35f) }, Glow);
    }
}
