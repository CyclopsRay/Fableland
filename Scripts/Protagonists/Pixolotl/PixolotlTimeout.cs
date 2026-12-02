using Godot;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>
/// Tiempo Muerto — Pixolotl's ultimate (v0.15, a PROPOSAL for the owner to discuss:
/// Pixolotl.gdd, Ultimate). She calls time out. A wave runs out from her to
/// <see cref="PixolotlDef.UltRadiusM"/> in <see cref="PixolotlDef.UltWaveSeconds"/>, and every
/// foe it reaches is sealed out of time in a bubble of her time cyan until the time-out ends:
/// stunned (no action, its pose held), Trapped (nothing shoves it) and silenced, after a small
/// seal hit. Her own time runs on — her bubbles keep flying and strike what is sealed. When the
/// time-out ends, every seal pops at once for the pop's damage. Time stops; nothing rewinds
/// (Shift is the rewind).
///
/// A node of the arena, not of her body: a Tab switch or her death mid-way does not strand a
/// foe in its seal, and an arena that ends lets every foe go (<see cref="_ExitTree"/>).
/// </summary>
public partial class PixolotlTimeout : Node2D
{
    private const string CueOwner = "pixolotl";
    private const string SilenceSource = "pixolotl_ult";

    private sealed class Seal
    {
        public ICombatTarget Foe;
        public Node2D Node;
        public PixolotlShell Shell;
    }

    private readonly List<Seal> _seals = new();
    private readonly HashSet<ulong> _reached = new();
    private Pixolotl _owner;
    private CombatSide _side;
    private Vector2 _centre;
    private float _radius;
    private float _endsAt;
    private float _age;
    private float _damageMultiplier = 1f;
    private bool _resumed;

    /// <summary>The radius the time-out stops, in world pixels.</summary>
    public float Radius => _radius;
    /// <summary>For checks: how many foes are sealed now.</summary>
    public int SealedCount => _seals.Count;
    public bool Resumed => _resumed;

    public void Begin(Pixolotl owner, Vector2 centre, float damageMultiplier)
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        _owner = owner;
        _side = owner.Side;
        _centre = centre;
        _radius = Units.Px(def.UltRadiusM);
        _endsAt = def.UltWaveSeconds + def.UltFreezeSeconds;
        _damageMultiplier = damageMultiplier;
        GlobalPosition = centre;
        CueBus.Emit(owner, "ult.cast", size: _radius, magnitude: def.UltFreezeSeconds);
        Reach(0f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_resumed) return;
        PixolotlDef def = CharacterTable.Pixolotl;
        float dt = (float)delta;
        bool waveRunning = _age < def.UltWaveSeconds;
        _age += dt;
        if (waveRunning) Reach(Mathf.Min(1f, _age / def.UltWaveSeconds) * _radius);
        _seals.RemoveAll(s => !IsInstanceValid(s.Node));
        if (_age >= _endsAt) Resume();
    }

    /// <summary>Seal every foe whose hit circle the wave's front has reached.</summary>
    private void Reach(float front)
    {
        foreach (ICombatTarget foe in CombatTargets.HostileTo(GetTree(), _side))
        {
            if (_reached.Contains(foe.TargetId) || foe.Invincible || foe.CurrentHp <= 0f) continue;
            if (foe.GlobalPosition.DistanceTo(_centre) - foe.HitRadius > front) continue;
            if (foe is not Node2D node || (IsInstanceValid(_owner) && !Fableland.Realms.Realm.SameAs(_owner, node))) continue;
            // Bodies only: a map's bell, tree or breakable (an Area) and Māra's images (static)
            // are hostile targets too, but a prop is not "out of time" (v0.15.7, the review).
            if (node is not CharacterBody2D) continue;
            _reached.Add(foe.TargetId);
            SealFoe(foe, node);
        }
    }

    private void SealFoe(ICombatTarget foe, Node2D node)
    {
        PixolotlDef def = CharacterTable.Pixolotl;
        // Out of time until the time-out ends, wherever in the wave it was caught.
        float frozen = Mathf.Max(0.1f, _endsAt - _age);
        float dealt = foe.TakeHit(new HitInfo(def.UltSealDamage * _damageMultiplier, Vector2.Zero, frozen)
            .FromRanged(CueOwner, "ult.seal", OwnerNode), _centre);
        Credit(dealt);
        if (!IsInstanceValid(node) || foe.CurrentHp <= 0f) return;   // the seal itself finished it
        foe.ApplyTrapped(frozen);
        foe.SetSilenced(SilenceSource, true);
        Vector2 at = node is IFeedbackBody body ? body.FeedbackCenter : node.GlobalPosition;
        float diameter = Mathf.Max(Units.Px(1.4f), foe.HitRadius * 2.4f);
        _seals.Add(new Seal { Foe = foe, Node = node, Shell = PixolotlShell.Wrap(node, at, diameter, time: true) });
    }

    /// <summary>Time comes back: every seal pops at once.</summary>
    private void Resume()
    {
        _resumed = true;
        PixolotlDef def = CharacterTable.Pixolotl;
        if (IsInstanceValid(_owner)) CueBus.Emit(_owner, "ult.resume", variant: _seals.Count);
        else CueBus.EmitAt(CueOwner, "ult.resume", _centre, side: _side, variant: _seals.Count, ownerClass: CueOwners.Projectile);
        foreach (Seal seal in _seals)
        {
            if (!IsInstanceValid(seal.Node)) continue;
            Release(seal);
            if (seal.Foe.CurrentHp <= 0f) continue;
            float dealt = seal.Foe.TakeHit(new HitInfo(def.UltPopDamage * _damageMultiplier, Vector2.Zero)
                .FromRanged(CueOwner, "ult.pop", OwnerNode), seal.Node.GlobalPosition);
            Credit(dealt);
        }
        _seals.Clear();
        QueueFree();
    }

    private static void Release(Seal seal)
    {
        seal.Foe.SetSilenced(SilenceSource, false);
        if (IsInstanceValid(seal.Shell)) seal.Shell.QueueFree();
    }

    public override void _ExitTree()
    {
        // An arena that ends mid-time-out: let every foe go (its stun and Trapped run out alone).
        foreach (Seal seal in _seals)
            if (IsInstanceValid(seal.Node)) Release(seal);
        _seals.Clear();
    }

    private Pixolotl OwnerNode => IsInstanceValid(_owner) ? _owner : null;

    private void Credit(float dealt)
    {
        if (IsInstanceValid(_owner)) _owner.ReportDamageDealt(dealt);
    }
}
