using Godot;
using System.Collections.Generic;

/// <summary>
/// A Pome Seed projectile — gravity-affected, spawned in waves by Pomegraknight's
/// E. Seeds of the same wave share a hit registry so the first seed to strike a
/// target deals full damage and later seeds of that wave deal the reduced amount.
///
/// Ground and Platform resolve a seed immediately without a damage hit, as specified
/// by Pomegraknight.gdd. SoftVolumes are Areas, so seeds pass through them. A BURNING seed
/// that comes down on a floor (v0.15) leaves a <see cref="PomeFirePatch"/> there.
///
/// State is in plain fields (<c>_velocity</c>, <c>_life</c>, <c>_resolved</c>; the rest is
/// set once by <see cref="Init"/>), for the rewind work to record.
/// </summary>
public partial class PomeSeed : Area2D
{
    // v0.15: 30 m/s² (was 37.5) with her 18.2 m/s throw: a seed sent straight up rises 5.5 m
    // above the fire point (was 1.3 m) and is in the air about 1.3 s (Pomegraknight.gdd).
    [Export] public float FallGravity = Units.Px(30f);   // avoid hiding Area2D.Gravity
    [Export] public float Lifetime = 6f;
    [Export] public float DamageFirst = 30f;
    [Export] public float DamageSubsequent = 6f;
    [Export] public float BurnDuration = 2f;
    [Export] public PackedScene FirePatchScene;    // a burning seed that lands on a floor lights one
    [Export] public Texture2D BurningTexture;      // the ember-hot aril with its flame tail

    private Vector2 _velocity;
    private HashSet<ulong> _waveHits;
    private bool _burning;
    private float _life = 6f;
    private float _dmgMult = 1f;
    private float _gravityScale = 1f;   // the owner's share of gravity at the throw (Zone6.gdd §7)
    private CharacterController _damageOwner;
    private CombatSide _side = CombatSide.Player;
    // The owner's content id, kept as a string: a seed outlives a Tab switch, and its hit
    // and its last cue still belong to whoever fired it.
    private string _cueOwner = "pomegraknight";
    private bool _resolved;   // a seed ends once: QueueFree is deferred, body_entered is not
    // What its hit is called: "s2.seed" for E's, "ult.seed" for the ult's burst (v0.15).
    private string _cueAction = "s2.seed";
    private Sprite2D _sprite;

    /// <summary>Called by the spawner right after AddChild (so it runs after _Ready).</summary>
    public void Init(Vector2 velocity, HashSet<ulong> waveHits, bool burning, float dmgMult = 1f,
        CharacterController damageOwner = null, string cueAction = null)
    {
        if (!string.IsNullOrEmpty(cueAction)) _cueAction = cueAction;
        _velocity = velocity;
        _waveHits = waveHits;
        _burning = burning;
        _dmgMult = dmgMult;
        _damageOwner = damageOwner;
        _gravityScale = damageOwner?.GravityScale ?? 1f;
        // A seed fights for whoever fired it, and looks for bodies on the other side.
        _side = damageOwner?.Side ?? CombatSide.Player;
        if (damageOwner != null) _cueOwner = damageOwner.FeedbackId;
        CombatTargets.AimMask(this, _side);
        _life = Lifetime;
        _sprite ??= GetNodeOrNull<Sprite2D>("Sprite2D");
        if (_burning && _sprite != null)
        {
            if (BurningTexture != null) _sprite.Texture = BurningTexture;
            else _sprite.SelfModulate = new Color(1f, 0.55f, 0.3f);
        }
        Turn();
    }

    public override void _Ready()
    {
        BodyEntered += OnBodyEntered;
        _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
    }

    /// <summary>The aril points where it flies (drawn pointing +X); its flame trails behind.</summary>
    private void Turn()
    {
        if (_sprite != null && _velocity.LengthSquared() > 1f) _sprite.Rotation = _velocity.Angle();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        _velocity.Y += FallGravity * _gravityScale * dt;
        Position += _velocity * dt;
        Turn();
        _life -= dt;
        if (_life <= 0f) QueueFree();
    }

    private void OnBodyEntered(Node2D body)
    {
        // Two bodies can be entered in one physics frame (a foe standing on the floor, the
        // floor and a wall): the seed is still alive for the second signal. First one wins.
        if (_resolved) return;
        _resolved = true;

        if (CombatTargets.TryGetHostile(body, _side, out ICombatTarget e))
        {
            ulong id = e.TargetId;
            float dmg;
            if (_waveHits != null && _waveHits.Contains(id))
            {
                dmg = DamageSubsequent;
            }
            else
            {
                dmg = DamageFirst;
                _waveHits?.Add(id);
            }

            Vector2 knock = (_velocity.LengthSquared() > 0.01f ? _velocity.Normalized() : Vector2.Down) * Units.Px(2.5f);
            // A projectile's hit: the victim is held for it, the owner never is.
            float dealt = e.TakeHit(new HitInfo(dmg * _dmgMult, knock, 0.1f)   // small gain-no for seeds
                .FromRanged(_cueOwner, _cueAction, _damageOwner), GlobalPosition);
            _damageOwner?.ReportDamageDealt(dealt);
            if (_burning) e.SetBurning(BurnDuration);
            QueueFree();
            return;
        }

        // Ground / Platform (or another terrain body) resolves the projectile without
        // applying its enemy hit or Burning effect. The seed is about to free itself, so the
        // cue carries a position and no source. A burning one that came DOWN on a floor sets
        // the ground there alight (v0.15); one that clips a platform rising, or a wall, does not.
        if (_burning && _velocity.Y > 0f) LeaveFirePatch();
        CueBus.EmitAt(_cueOwner, "s2.seed.expire", GlobalPosition, null, _side,
            direction: _velocity.LengthSquared() > 0.01f ? _velocity.Normalized() : Vector2.Down,
            tag: _burning ? "burning" : null, ownerClass: CueOwners.Projectile);
        QueueFree();
    }

    /// <summary>Light a fire patch on the floor right under where the seed came down: a short
    /// ray down through the landing point finds the surface (Ground or Platform, top side up —
    /// a wall or a ceiling grows no fire).</summary>
    private void LeaveFirePatch()
    {
        if (FirePatchScene == null || !IsInsideTree()) return;
        Vector2 from = GlobalPosition + new Vector2(0f, -Units.Px(0.75f));
        Vector2 to = GlobalPosition + new Vector2(0f, Units.Px(0.75f));
        uint floors = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1));
        var hit = GetWorld2D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters2D.Create(from, to, floors));
        if (hit.Count == 0) return;
        if (((Vector2)hit["normal"]).Y > -0.5f) return;
        PomeFirePatch.Ignite(FirePatchScene, GetParent(), (Vector2)hit["position"], _side, _cueOwner);
    }
}
