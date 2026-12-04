using Godot;
using Fableland.Data;
using Fableland.Realms;

/// <summary>
/// Last Breath (KingdomOfHorror.gdd §4, skill 1): a soul destroyed by an attack at level 4 or more does
/// not vanish — this node takes its place, swells where it died, then bursts. The soul itself is
/// freed on the tick it dies (the cap, the groups and every kill count read that; KNOWLEDGE v0.12.17),
/// so the swell needs a body that outlives it, as a death clip does (<see cref="FoeHusk"/>). It is
/// drawn and it bursts, and nothing else: not a foe, not a target, in no group.
///
/// <see cref="Detonate"/> is the one blast, Burst's too (skill 2).
/// </summary>
public partial class SoulBlast : Node2D
{
    private SoulBlastNumbers _blast;
    private float _swellSec;
    private float _left;
    private float _damage;
    private int _level;
    private string _owner;
    private SoulShape _shape;
    private bool _swelling;

    /// <summary>Seconds left before the blast — for checks.</summary>
    public float Left => _left;

    /// <summary>Leave a swelling soul at <paramref name="at"/>, under <paramref name="parent"/>. Its blast
    /// deals <paramref name="damage"/> (already × the soul's ATK) after <paramref name="swellSec"/>.</summary>
    public static SoulBlast Leave(Node parent, Vector2 at, string owner, int level, float radiusPx, float facing,
                                  SoulBlastNumbers blast, float swellSec, float damage, int zIndex)
    {
        if (parent == null || blast == null) return null;
        var node = new SoulBlast
        {
            Name = "SoulLastBreath", ZIndex = zIndex, _blast = blast, _swellSec = swellSec, _left = swellSec,
            _damage = damage, _level = level, _owner = owner,
        };
        node._shape = new SoulShape { Name = "Shape", Radius = radiusPx, Facing = facing };
        node.AddChild(node._shape);
        parent.AddChild(node);
        node.GlobalPosition = at;
        return node;
    }

    public override void _Ready()
    {
        _swelling = true;
        // The foes' red tell, and its round reach as the "swell" ring (a telegraph's lane would mislead).
        CueBus.StartAt(_owner, "telegraph", this, GlobalPosition, CombatSide.Foe, variant: _level,
            magnitude: _swellSec, ownerClass: CueOwners.Foe);
        CueBus.EmitAt(_owner, "swell", GlobalPosition, this, CombatSide.Foe, variant: _level,
            size: Units.Px(_blast.RadiusM), magnitude: _swellSec, ownerClass: CueOwners.Foe);
    }

    public override void _ExitTree()
    {
        if (_swelling) CueBus.StopAt(_owner, "telegraph", this, ownerClass: CueOwners.Foe);
        _swelling = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _left -= dt;
        _shape.Swell = _swellSec > 0f ? 1f - Mathf.Max(0f, _left) / _swellSec : 1f;
        _shape.Advance(dt);
        if (_left > 0f) return;

        _swelling = false;
        CueBus.StopAt(_owner, "telegraph", this, ownerClass: CueOwners.Foe);
        Detonate(this, GlobalPosition, _blast, _damage, _owner, "s1.breath", this);
        CueBus.EmitAt(_owner, "s1.breath", GlobalPosition, this, CombatSide.Foe, variant: _level,
            size: Units.Px(_blast.RadiusM), ownerClass: CueOwners.Foe);
        QueueFree();
    }

    /// <summary>
    /// The blast (KingdomOfHorror.gdd §4): every body on the player's side that it reaches — its centre
    /// within the radius plus that body's own radius (KNOWLEDGE v0.1.5) — in the realm of
    /// <paramref name="at"/>, takes <paramref name="damage"/> and the stun through its own hit intake.
    /// <paramref name="owner"/> and <paramref name="action"/> name it for feedback; <paramref name="attacker"/>
    /// is the body it came from while it lives. Returns how many it struck.
    /// </summary>
    public static int Detonate(Node2D asker, Vector2 at, SoulBlastNumbers blast, float damage, string owner,
                               string action, Node2D attacker)
    {
        if (asker == null || !asker.IsInsideTree()) return 0;
        RealmInstance realm = Realm.Of(at);
        float reach = Units.Px(blast.RadiusM);
        int struck = 0;
        foreach (ICombatTarget target in CombatTargets.HostileTo(asker.GetTree(), CombatSide.Foe))
        {
            if (target is not Node2D node || Realm.Of(node) != realm) continue;
            Vector2 to = node.GlobalPosition - at;
            if (to.Length() > reach + target.HitRadius) continue;
            Vector2 shove = (to.LengthSquared() > 0.01f ? to.Normalized() : Vector2.Up) * Units.Px(blast.KnockbackMps);
            var hit = new HitInfo(damage, shove, blast.StunSec).FromRanged(owner, action, attacker);
            if (target.TakeHit(hit, at) > 0f) struck++;
        }
        return struck;
    }
}
