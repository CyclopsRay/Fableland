using Godot;
using System;

/// <summary>
/// PumpKing's thrown head — a lobbed bomb (v0.15, the owner: "remove the bouncing effect. It
/// explodes on hit"). Manual kinematic flight (no RigidBody2D): his share of gravity at the throw
/// and a terminal fall speed, one <c>MoveAndCollide</c> a tick. It goes off on its FIRST contact
/// with anything it can touch:
///  - a body it fights: its contact damage, then the blast;
///  - the ground, a wall or a ceiling (the Ground layer);
///  - a one-way platform it comes DOWN onto. It flies up through one, as a body jumps through
///    one: that is the platform's own one-way rule, not a rule of the head's;
/// or by its thrower's hand — BA again while it flies (the air burst), Shift (his soul leaving) —
/// or after its lifetime (<c>shots.head.lifetimeSec</c>: a head that fell out of the world). Soft volumes (water,
/// foliage, cloud) are not on its mask: it falls through them to whatever is under them.
///
/// Until v0.15 it bounced and rolled (and on a slope ran on at a capped roll); a head released by
/// Soul Form went off with no blast. Both are gone (PumpKing.gdd, decisions log).
///
/// The head fights for whoever launched it (<see cref="CombatSide"/>): the player's PumpKing
/// throws at foes, the BOSS PumpKing at the player.
/// </summary>
public partial class PumpKingHead : CharacterBody2D
{
    /// <summary>Its terminal fall speed, m/s: a head thrown off a height carries far on it (a
    /// brain that aims must fly the same cap).</summary>
    public static float MaxFallMps => Fableland.Data.PumpKingNumbers.Protagonist.Shots.Head.MaxFallMps;   // for code with no head at hand
    [Export] public float FallGravity = Units.Gravity;        // 4096 px/s² (never "Gravity" — shadows CharacterBody2D)
    [Export] public float ExplosionAnimHold = 0.65f;          // seconds from Explode() to QueueFree, covers the 0.583 s explode clip
    [Export] public float ExplosionVisualScale = 0.55f;       // Sprite2D scale during "explode" so 384-px art covers the 3 m / 192 px explosion diameter

    public bool Exploded => _exploded;

    // ── Heads falling together (v0.15 round 3, the owner: "at a very short time frame if receive
    // damage from multiple heads, the consequent only deals 25% dmg") ──────────────────────────
    /// <summary>A hit from another head within this many seconds of a head's full hit on the same
    /// body deals <see cref="VolleyShare"/> of its damage. A BOSS's three heads, 20° apart, land on
    /// one spot within about a third of a second; a second throw is at least 1.5 s later.</summary>
    public static float VolleyWindowSeconds => Fableland.Data.PumpKingNumbers.Protagonist.Shots.Head.Volley.WindowSec;   // for checks
    public static float VolleyShare => Fableland.Data.PumpKingNumbers.Protagonist.Shots.Head.Volley.DamageShare;
    /// <summary>Its numbers (v0.16): its thrower's <c>shots.head</c>, handed at <see cref="Init"/>.</summary>
    private Fableland.Data.PumpKingHeadNumbers _n;
    /// <summary>Per body: the head that last hit it in full, and the physics tick it did.</summary>
    private static readonly System.Collections.Generic.Dictionary<ulong, (ulong Head, ulong Tick)> FullHits = new();

    /// <summary>The share of its damage this head's hit on <paramref name="target"/> deals now: 1,
    /// or <see cref="VolleyShare"/> when ANOTHER head hit it in full within the window. A full hit
    /// opens the window, a reduced one does not stretch it, and a head's own blast after its own
    /// contact is whole (one head). Its shove stays whole: the owner spoke of damage. On the head
    /// itself, so it holds however the heads come — one throw's three, or two throws, or two
    /// PumpKings'.</summary>
    private float VolleyScale(ICombatTarget target)
    {
        ulong now = Engine.GetPhysicsFrames();
        // Ticks of game time: a check speeds both up together, the game runs both at 60.
        ulong window = (ulong)Mathf.Max(1, Mathf.RoundToInt(_n.Volley.WindowSec * Engine.PhysicsTicksPerSecond
                                                          / Mathf.Max(0.01f, (float)Engine.TimeScale)));
        ulong me = GetInstanceId();
        if (FullHits.TryGetValue(target.TargetId, out var last) && last.Head != me && now - last.Tick <= window)
            return _n.Volley.DamageShare;
        FullHits[target.TargetId] = (me, now);
        if (FullHits.Count > 64)
        {
            var stale = new System.Collections.Generic.List<ulong>();
            foreach (var pair in FullHits) if (now - pair.Value.Tick > window) stale.Add(pair.Key);
            foreach (ulong key in stale) FullHits.Remove(key);
        }
        return 1f;
    }
    /// <summary>How the head went off: <c>null</c> on a contact or its lifetime, <c>"air"</c> by
    /// its thrower's BA, <c>"soul"</c> by his Shift. The blast cue carries it as its tag.</summary>
    public string ExplodedBy { get; private set; }

    private Vector2 _velocity;
    private Node2D _owner;
    private float _gravityScale = 1f;   // the thrower's share of gravity at the throw (Zone6.gdd §7)
    private string _cueOwner = "pumpking";   // whose style the head's cues and hits take
    private float _dmgMult = 1f;
    private Action _onResolved;
    private CombatSide _side = CombatSide.Player;
    private float _explosionRadius;
    private float _explosionDamage;
    private float _explosionKnockback;

    private bool _initialized;
    private bool _exploded;
    private float _age;
    private float _freeTimer;

    private Vector2 _baseSpriteScale;
    private Sprite2D _sprite;
    private AnimationPlayer _anim;

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("Sprite2D");
        _anim = GetNode<AnimationPlayer>("AnimationPlayer");
        _baseSpriteScale = _sprite.Scale;   // captured before Init overwrites it
    }

    /// <summary>Called by the launching skill right after AddChild (so it runs after _Ready).</summary>
    public void Init(Vector2 launchVelocity, Node2D owner, float scaleMult, float dmgMult,
        float explosionRadius, float explosionDamage, float explosionKnockback, Action onResolved,
        CombatSide side = CombatSide.Player, Fableland.Data.PumpKingHeadNumbers numbers = null)
    {
        _n = numbers ?? Fableland.Data.PumpKingNumbers.Protagonist.Shots.Head;   // a check's bare head: the protagonist's
        _gravityScale = owner is CharacterController launcher ? launcher.GravityScale : 1f;
        _owner = owner;   // credited with the damage the head deals (Credit); the mask below never
                           // includes the launcher's own layer, so no collision exception is needed.
        // The head looks for bodies on the other side: the Foes layer when the player's
        // PumpKing threw it (the scene's authored mask), the Player layer when the BOSS did.
        _side = side;
        CombatTargets.AimMask(this, side);
        if (owner is IFeedbackBody thrower) _cueOwner = thrower.FeedbackId;
        _dmgMult = dmgMult;
        _explosionRadius = explosionRadius;
        _explosionDamage = explosionDamage;
        _explosionKnockback = explosionKnockback;
        _onResolved = onResolved;
        _velocity = launchVelocity;

        _sprite.Scale = _baseSpriteScale * scaleMult;
        _anim.Play("roll");
        _initialized = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_initialized) return;
        float dt = (float)delta;

        if (_exploded)
        {
            _freeTimer -= dt;
            if (_freeTimer <= 0f) QueueFree();
            return;
        }

        _age += dt;
        if (_age >= _n.LifetimeSec) { Explode(); return; }

        _velocity.Y += FallGravity * _gravityScale * dt;
        float cap = Units.Px(_n.MaxFallMps);
        _velocity.Y = Mathf.Clamp(_velocity.Y, -cap, cap);

        KinematicCollision2D col = MoveAndCollide(_velocity * dt);
        if (col != null)
        {
            // The first thing it touches sets it off: a body it fights takes the contact
            // damage first; anything else (ground, wall, ceiling, a platform from above) is
            // just where it bursts. MoveAndCollide stopped it at the contact.
            if (!TryStrike(col)) Explode();
            return;
        }

        // Cosmetic: the roll art carries its own spin, so flip instead of rotating the node.
        _sprite.FlipH = _velocity.X < 0f;
    }

    /// <summary>Touching a body the head fights: contact damage, then it goes off.</summary>
    private bool TryStrike(KinematicCollision2D col)
    {
        if (!CombatTargets.TryGetHostile(col.GetCollider(), _side, out ICombatTarget target)) return false;
        Credit(target.TakeHit(new HitInfo(_n.ContactDamage * _dmgMult * VolleyScale(target), Vector2.Zero)
            .FromRanged(_cueOwner, "ba.head", _owner), GlobalPosition));
        Explode();
        return true;
    }

    /// <summary>The blast. Idempotent — a contact, the lifetime and its thrower's hand can race
    /// to it. <paramref name="by"/> says who set it off when it was not a contact: <c>"air"</c>
    /// (his BA while it flies), <c>"soul"</c> (his Shift: the head on his neck, or the one out).
    /// Every cause deals the full blast (until v0.15 a head that went off by itself while he was
    /// a soul dealt none).</summary>
    public void Explode(string by = null)
    {
        if (_exploded) return;
        _exploded = true;
        ExplodedBy = by;

        // One cue for the blast, with its real radius. What it shakes or sounds like is a
        // listener's table row; the tag lets a row dress the soul's blast as the soul's.
        CueBus.EmitAt(_cueOwner, "ba.explode", GlobalPosition, null, _side, size: _explosionRadius,
            magnitude: _explosionDamage, tag: by, ownerClass: CueOwners.Projectile);
        DealExplosion();
        _onResolved?.Invoke();

        _velocity = Vector2.Zero;

        var shape = GetNode<CollisionShape2D>("CollisionShape2D");
        shape.SetDeferred(CollisionShape2D.PropertyName.Disabled, true);

        _sprite.FlipH = false;
        _sprite.Scale = Vector2.One * ExplosionVisualScale;
        _anim.Play("explode");

        _freeTimer = ExplosionAnimHold;
    }

    /// <summary>Explosion ownership lives on the projectile, not a transient
    /// protagonist body, so a flying head still damages foes after Tab. It hits
    /// whoever the head's side fights — foes for the player's head, the player for the BOSS's.</summary>
    private void DealExplosion()
    {
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), _side))
        {
            Vector2 to = foe.GlobalPosition - GlobalPosition;
            float distance = to.Length();
            if (distance - foe.HitRadius > _explosionRadius) continue;

            Vector2 knock = (distance > 0.01f ? to / distance : Vector2.Right) * _explosionKnockback;
            Credit(foe.TakeHit(new HitInfo(_explosionDamage * VolleyScale(foe), knock).FromRanged(_cueOwner, "ba.explode", _owner),
                GlobalPosition));
        }
    }

    /// <summary>What the head dealt is its thrower's, while the thrower is still there (a Tab
    /// switch frees the body and the head flies on): omni-vamp and the like hear it (audit
    /// v0.11.1 #14).</summary>
    private void Credit(float dealt)
    {
        if (dealt > 0f && _owner is CharacterController thrower && IsInstanceValid(thrower)) thrower.ReportDamageDealt(dealt);
    }
}
