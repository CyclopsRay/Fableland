using Godot;

/// <summary>
/// The lingering micro-hazard left by a landed <see cref="PoopProjectile"/> (FOES §4).
/// A <see cref="Hazard"/> subclass so it reuses the box-from-BoxSize + per-body ticking
/// machinery; it only damages the player (a seagull dropping shouldn't hurt other foes)
/// and self-frees after <see cref="Life"/> seconds.
///
/// <see cref="BoxSize"/>, <see cref="Damage"/>, and <see cref="Life"/> are set by the
/// projectile before AddChild (object initializer), so base._Ready sees the box size.
///
/// <b>Its look</b> is <see cref="Art"/>, a small scene the projectile hands over (the puddle,
/// drawn standing on its own origin). It is laid on the surface under the box and fades with
/// the last of the hazard's life. Presentation only: the box is still what hurts, where it
/// always was. With no <see cref="Art"/> the tinted box is its look, as before.
/// </summary>
public partial class PoopHazard : Hazard
{
    public float Damage = 30f;
    public float Life = 3f;
    /// <summary>The puddle's picture — a <see cref="Node2D"/> scene whose origin is the ground
    /// under it. Set before AddChild. Null: the tinted box.</summary>
    public PackedScene Art;

    private const float FadeSeconds = 0.4f;   // the last of its life is spent fading
    private float _life;
    private Node2D _art;
    private bool _artLaid;
    // FOES §4: "30 base damage on contact" — once for each body, not every hazard tick (four
    // a second for 3 s would be 360). Audit v0.11.1 #11, fixed v0.12.4.
    private readonly System.Collections.Generic.HashSet<ulong> _struck = new();

    protected override bool HasOwnArt => _art != null;

    public override void _Ready()
    {
        if (Art != null)
        {
            _art = Art.Instantiate<Node2D>();
            AddChild(_art);
        }
        base._Ready();
        _life = Life;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (_art != null)
        {
            if (!_artLaid) LayArt();
            _art.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_life / FadeSeconds, 0f, 1f));
        }
        _life -= (float)delta;
        if (_life <= 0f) QueueFree();
    }

    /// <summary>Stand the picture on the surface the poop landed on. The box is centred where
    /// the projectile was on the tick it touched — a few pixels above the ground or below it,
    /// by its speed — so the surface is looked for through the box's own height.</summary>
    private void LayArt()
    {
        _artLaid = true;
        float reach = BoxSize.Y;
        uint mask = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1));
        var query = PhysicsRayQueryParameters2D.Create(
            GlobalPosition + new Vector2(0f, -reach), GlobalPosition + new Vector2(0f, reach), mask);
        var hit = GetWorld2D().DirectSpaceState.IntersectRay(query);
        float surfaceY = hit.Count > 0 ? ((Vector2)hit["position"]).Y : GlobalPosition.Y + BoxSize.Y * 0.5f;
        _art.GlobalPosition = new Vector2(GlobalPosition.X, surfaceY);
    }

    protected override void ApplyTick(Node2D body)
    {
        // Player-only: bypasses i-frames via ApplyHazard, like any hazard tick.
        if (body is not CharacterController player || !_struck.Add(player.GetInstanceId())) return;
        player.ApplyHazard(Damage, Vector2.Zero);
        RaiseTickCue(player, Damage);
    }

    protected override string DefaultCueKind => "poop";

    protected override Color TintFill => new Color(0.45f, 0.32f, 0.12f, 0.5f);
    protected override Color TintEdge => new Color(0.3f, 0.2f, 0.08f, 0.9f);
}
