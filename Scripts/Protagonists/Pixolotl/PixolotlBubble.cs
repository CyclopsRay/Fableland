using Godot;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>
/// Pooled deterministic bubble. Its motion is a function of launch data plus local
/// simulation age; on the field's tape it is that age (<c>PixolotlBubble.Rewind.cs</c>).
///
/// Three circles since v0.15 (Pixolotl.gdd, Basic Attack): the root shape is a large FOE
/// trigger (Foes only); a small child <c>TerrainProbe</c> sees solid Ground only, so a bubble
/// passes every one-way Platform and pops only when its core is in the ground; and the
/// sprite is drawn smaller than either reach. All three come from her file's
/// <c>shots.bubble</c> (<see cref="PixoBubble"/>).
///
/// It fights for whoever fires it (v0.19.3): a protagonist's bubbles look for foes, a BOSS Pixolotl's for
/// the player (<see cref="Side"/>, as PumpKing's head and Pomegraknight's seeds do).
/// </summary>
public partial class PixolotlBubble : Area2D
{
    /// <summary>The bubble's picture (Unity's, cut by Tools/pixolotl/cut_bubbles.py).</summary>
    private const string SpritePath = "res://Assets/Sprites/Protagonists/Pixolotl/Bubble/pixo_bubble.png";
    private static Texture2D _sprite;
    private static bool _spriteLooked;

    private Pixolotl _owner;
    private Vector2 _origin;
    private Vector2 _launchVelocity;
    private float _age;
    private float _damageMultiplier = 1f;
    private bool _active;
    private CombatSide _side = CombatSide.Player;
    private readonly HashSet<ulong> _hitTargets = new();
    private Area2D _terrainProbe;

    /// <summary>Its numbers: <c>shots.bubble</c> of the Pixolotl whose pool this is, handed over
    /// before it enters the tree (its <c>_Ready</c> sizes its circles) and again by whoever
    /// fires it. A bubble nobody handed any reads her file.</summary>
    public PixoBubble Numbers { get; set; }
    private PixoBubble B => Numbers ??= PixolotlNumbers.File.Shots.Bubble;

    public bool Active => _active;
    public Pixolotl TemporalOwner => _owner;
    /// <summary>The side it fights for: its pool's, taken from the Pixolotl who makes it or fires it. It
    /// stays when she leaves (a Tab), so a body of the other side never adopts it.</summary>
    public CombatSide Side => _side;
    public float LocalAge => _age;

    public override void _Ready()
    {
        // The foe trigger: the scene's own shape, sized from the table, seeing only the other side —
        // the Foes layer for a protagonist's bubble, the Player layer for a boss's.
        CollisionMask = 0;
        CombatTargets.AimMask(this, _side);
        var trigger = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
        if (trigger != null) trigger.Shape = new CircleShape2D { Radius = Units.Px(B.FoeDiameterM * 0.5f) };
        BodyEntered += OnBodyEntered;

        // The terrain probe: the bubble's core, on Ground only — a Platform is passed through.
        // It stays MONITORABLE (on no layer, so nothing can find it): Godot files a
        // non-monitorable Area2D in its static broadphase tree, which never pairs with a
        // StaticBody2D, and the probe would fly through every wall (KNOWLEDGE v0.15).
        _terrainProbe = new Area2D { Name = "TerrainProbe", CollisionLayer = 0, CollisionMask = 0 };
        _terrainProbe.SetCollisionMaskValue(Units.LayerGround, true);
        _terrainProbe.AddChild(new CollisionShape2D
        {
            Name = "CollisionShape2D",
            Shape = new CircleShape2D { Radius = Units.Px(B.TerrainDiameterM * 0.5f) },
        });
        _terrainProbe.BodyEntered += OnTerrainBodyEntered;
        AddChild(_terrainProbe);
        Deactivate();
    }

    /// <summary>How big the bubble is drawn, in world pixels across.</summary>
    public float VisualDiameterPx => Units.Px(B.VisualDiameterM);

    public void Activate(Pixolotl owner, Vector2 origin, Vector2 launchVelocity, float damageMultiplier)
    {
        _owner = owner;
        if (owner != null)
        {
            Numbers = owner.Numbers.Shots.Bubble;
            _side = owner.Side;
        }
        CombatTargets.AimMask(this, _side);
        _origin = origin;
        _launchVelocity = launchVelocity;
        _damageMultiplier = damageMultiplier;
        _age = 0f;
        _hitTargets.Clear();
        _active = true;
        Monitoring = true;
        Monitorable = true;
        if (_terrainProbe != null) _terrainProbe.Monitoring = true;
        Visible = true;
        ProcessMode = ProcessModeEnum.Inherit;
        GlobalPosition = _origin;
        QueueRedraw();
    }

    public void BindOwner(Pixolotl owner)
    {
        _owner = owner;
        if (owner != null) _side = owner.Side;
    }

    public void Deactivate()
    {
        // A bubble that lived out its whole life pops where it is; one that met the ground has
        // raised its pop already (OnTerrainBodyEntered); a pooled or reset one raises nothing.
        if (_active && _age >= B.LifetimeSec) RaisePop("expire");
        _active = false;
        Monitoring = false;
        Monitorable = false;
        if (_terrainProbe != null) _terrainProbe.Monitoring = false;
        Visible = false;
        ProcessMode = ProcessModeEnum.Disabled;
        _owner = null;
        _hitTargets.Clear();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_active) return;
        float localDelta = _owner != null && IsInstanceValid(_owner)
            ? _owner.GetActDelta((float)delta)
            : (float)delta;
        _age += localDelta;
        if (_age >= B.LifetimeSec)
        {
            Deactivate();
            return;
        }
        ApplyAge();
    }

    private void ApplyAge()
    {
        float launch = B.DirectionalSec;
        float brake = B.BrakeSec;
        Vector2 position;

        if (_age <= launch)
        {
            position = _origin + _launchVelocity * _age;
        }
        else
        {
            Vector2 launchEnd = _origin + _launchVelocity * launch;
            float brakeAge = Mathf.Min(_age - launch, brake);
            float xDistance = _launchVelocity.X * (brakeAge - brakeAge * brakeAge / (2f * brake));
            float riseVelocity = -Units.Px(B.RiseSpeedMps);
            float yDistance = ((_launchVelocity.Y + riseVelocity) * 0.5f) * brakeAge;
            position = launchEnd + new Vector2(xDistance, yDistance);
            if (_age > launch + brake)
                position += Vector2.Up * Units.Px(B.RiseSpeedMps) * (_age - launch - brake);
        }

        GlobalPosition = position;
        QueueRedraw();
    }

    private void OnBodyEntered(Node2D body)
    {
        if (!_active) return;
        // The trigger sees only the other side's layer (v0.15, v0.19.3): terrain is the probe's business.
        if (!CombatTargets.TryGetHostile(body, _side, out ICombatTarget foe)) return;
        ulong id = foe.TargetId;
        if (!_hitTargets.Add(id)) return;
        // Named for the feedback directors; "pixolotl" as a string, because a bubble outlives
        // a Tab switch and its owner may be benched (Gameplay.gdd A.3).
        float dealt = foe.TakeHit(new HitInfo(B.Damage * _damageMultiplier,
            Vector2.Zero, 0f).FromRanged(CueOwner, "ba.bubble", IsInstanceValid(_owner) ? _owner : null), GlobalPosition);
        _owner?.ReportDamageDealt(dealt);
        // Enemy contact never despawns the bubble.
    }

    private void OnTerrainBodyEntered(Node2D body)
    {
        // Only solid Ground reaches here: SoftVolumes are Areas, Platforms are off the mask.
        if (!_active) return;
        RaisePop("terrain");
        // Godot refuses an Area's monitoring switches inside the in/out signals it is flushing
        // ("Function blocked during in/out signal"), so the bubble stops counting now and leaves
        // the physics world just after. Rented again before then, it stays live.
        _active = false;
        Visible = false;
        CallDeferred(MethodName.FinishPop);
    }

    private void FinishPop()
    {
        if (!_active) Deactivate();
    }

    private const string CueOwner = "pixolotl";

    /// <summary>The bubble bursts (Feedback.gdd §6: <c>pixolotl / ba.bubble.pop</c>, class
    /// <c>projectile</c>): on the ground it hit, or where its life ran out.</summary>
    private void RaisePop(string tag) =>
        CueBus.EmitAt(CueOwner, "ba.bubble.pop", GlobalPosition, side: _side,
            size: VisualDiameterPx * 0.5f, tag: tag, ownerClass: CueOwners.Projectile);

    public override void _Draw()
    {
        if (!_active) return;
        // v0.15: Unity's bubble, drawn smaller than either of its reaches (BubbleVisualDiameterM).
        float diameter = VisualDiameterPx;
        if (!_spriteLooked)
        {
            _spriteLooked = true;
            _sprite = ResourceLoader.Exists(SpritePath) ? ResourceLoader.Load<Texture2D>(SpritePath) : null;
        }
        if (_sprite != null)
        {
            DrawTextureRect(_sprite, new Rect2(-diameter * 0.5f, -diameter * 0.5f, diameter, diameter), false);
            return;
        }
        DrawCircle(Vector2.Zero, diameter * 0.5f, new Color(1f, 0.56f, 0.81f, 0.6f));
        DrawArc(Vector2.Zero, diameter * 0.5f, 0f, Mathf.Tau, 24, new Color(1f, 0.95f, 0.98f, 0.9f), Units.ViewPx(2f));
    }
}
