using Godot;
using Fableland.Data;

/// <summary>
/// Seagull Poop (FOES.gdd §4, Skill 1) — falls with gravity, deals its damage on a
/// direct hit mid-air, and on reaching a surface spawns a short-lived
/// <see cref="PoopHazard"/> that lingers (3 s) dealing the same damage. Reuses the
/// existing Hazard ticking machinery for the linger (T30 §2), rather than re-inventing it.
///
/// <see cref="Init"/> runs after AddChild; the lifetime is seeded in _Ready so the
/// projectile never self-frees on the first physics frame (KNOWLEDGE caveat).
/// </summary>
public partial class PoopProjectile : Area2D
{
    [Export] public float FallGravity = Units.Gravity;   // avoid hiding Area2D.Gravity
    /// <summary>The gull's poop numbers (Foes/Seagull.json, <c>skill1</c>): handed over by the gull
    /// before AddChild; a poop placed with none (a check) reads the gull's file.</summary>
    public SeagullPoop Numbers;
    /// <summary>The puddle's picture, handed to the <see cref="PoopHazard"/> it leaves (a
    /// Node2D scene standing on its own origin). Presentation only; none: the tinted box.</summary>
    [Export] public PackedScene SplatScene;

    private float _damage;
    private Vector2 _vel;
    private float _life;
    private bool _spent;

    /// <summary>Called by the seagull right after AddChild (so it runs after _Ready).</summary>
    public void Init(float damage) => _damage = damage;

    /// <summary>The dropper's share of gravity at the drop (Docs/Zone6.gdd §7).</summary>
    public float GravityScale = 1f;

    public override void _Ready()
    {
        SetCollisionLayerValue(Units.LayerProjectile, true);
        SetCollisionMaskValue(Units.LayerPlayer, true);
        SetCollisionMaskValue(Units.LayerGround, true);
        SetCollisionMaskValue(Units.LayerPlatform, true);
        BodyEntered += OnBodyEntered;
        Numbers ??= Balance.Load<SeagullNumbers>(SeagullNumbers.Path).Skill1;
        _damage = Numbers.Damage;
        _life = Numbers.LifetimeSec;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_spent) return;
        float dt = (float)delta;
        _vel.Y += FallGravity * GravityScale * dt;
        Position += _vel * dt;
        _life -= dt;
        if (_life <= 0f) QueueFree();
    }

    private void OnBodyEntered(Node2D body)
    {
        if (_spent) return;

        // Direct hit on the player during the drop (FOES §4: "Yes — direct hit deals it").
        if (body is CharacterController player)
        {
            _spent = true;
            player.TakeHit(new HitInfo(_damage, new Vector2(0f, Units.Px(Numbers.KnockbackMps)), Numbers.StunSec).FromRanged("seagull", "s1.poop"),
                GlobalPosition);
            QueueFree();
            return;
        }

        // Surface (Ground/Platform) while falling → land and leave a lingering hazard.
        if (_vel.Y > 0f)
        {
            _spent = true;
            var box = new Vector2(Units.Px(Numbers.PuddleWidthM), Units.Px(Numbers.PuddleHeightM));
            var h = new PoopHazard { BoxSize = box, Damage = _damage, Life = Numbers.LingerSec, Art = SplatScene };
            GetParent().AddChild(h);
            h.GlobalPosition = GlobalPosition;
            QueueFree();
        }
    }
}
