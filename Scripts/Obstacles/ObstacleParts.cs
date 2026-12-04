namespace Fableland.Obstacles;

using Godot;

/// <summary>
/// A stretch of an obstacle's body that radius-tested attacks land on (KingdomOfHorror.gdd §5.1):
/// every attack in the game treats a target as a circle (<see cref="ICombatTarget.HitRadius"/>), and a
/// vine is long, so it is laid with a row of these along its grown length. Each hands its hits to
/// the one obstacle, which keeps one pool of health and lets one attack count once however many of
/// them it covers; all of them answer to the obstacle's <see cref="TargetId"/>, so a wave that
/// remembers whom it hit remembers the whole vine. In the "enemy" group only while it covers some
/// of the grown body: a stump has none.
/// </summary>
public partial class ObstacleCell : Node2D, IObstacleTarget
{
    private readonly HauntedObstacle _owner;
    private bool _listed;

    public ObstacleCell() { }

    public ObstacleCell(HauntedObstacle owner, int index)
    {
        _owner = owner;
        Name = $"Cell{index}";
    }

    public float Radius { get; set; }

    /// <summary>Whether attacks find it now (it covers part of the grown body).</summary>
    public bool Listed
    {
        get => _listed;
        set
        {
            if (_listed == value) return;
            _listed = value;
            if (value) AddToGroup(CombatTargets.EnemyGroup);
            else RemoveFromGroup(CombatTargets.EnemyGroup);
        }
    }

    public CombatSide Side => CombatSide.Foe;
    public float HitRadius => Radius;
    public float MaxHP => _owner?.MaxHp ?? 0f;
    public float CurrentHp => _owner?.Hp ?? 0f;
    public bool Invincible => _owner == null || !_owner.Hittable;
    public ulong TargetId => _owner?.GetInstanceId() ?? GetInstanceId();
    public float TakeHit(HitInfo hit, Vector2 sourcePos) => _owner?.Receive(hit, sourcePos, GlobalPosition) ?? 0f;
    public void SetBurning(float duration) => _owner?.SetBurning(duration);
    public void ApplyTrapped(float duration) { }
    public void AddImpulse(Vector2 impulse) { }
    public void Execute() => _owner?.CutDown();
    public void SetContinuousExternalVelocity(string source, Vector2 velocity) { }
    public void ClearContinuousExternalVelocity(string source) { }
    public void SetMoveSpeedScale(string source, float scale) { }
    public void SetJumpHeightScale(string source, float scale) { }
    public void SetSilenced(string source, bool on) => _owner?.SetSilenced(source, on);
    public void SetSightLimit(string source, float metres) => _owner?.SetSightLimit(source, metres);
    public void ClearSightLimit(string source) => _owner?.ClearSightLimit(source);
}

/// <summary>
/// An obstacle's solid body (KingdomOfHorror.gdd §5.2): on the Ground layer, so nobody walks
/// through it, fighters or foes, and every shot that stops on the ground stops on it — and a body
/// that does not collide with the ground (the soul) passes through with no rule of its own. It is
/// also on the Foes layer and a target itself, so a shot that finds its targets by touching them
/// (a seed, a bubble, a head) hits the vine it touches. Never in a group: radius-tested attacks find
/// the <see cref="ObstacleCell"/>s.
/// </summary>
public partial class ObstacleSolid : StaticBody2D, IObstacleTarget
{
    private readonly HauntedObstacle _owner;

    public ObstacleSolid() { }

    public ObstacleSolid(HauntedObstacle owner)
    {
        _owner = owner;
        Name = "Solid";
        CollisionLayer = 0;
        CollisionMask = 0;
        SetCollisionLayerValue(Units.LayerGround, true);
        SetCollisionLayerValue(Units.LayerFoes, true);
        BoxShape = new CollisionShape2D { Name = "Shape", Shape = new RectangleShape2D { Size = Vector2.One }, Disabled = true };
        AddChild(BoxShape);
    }

    public CollisionShape2D BoxShape { get; }

    public CombatSide Side => CombatSide.Foe;
    public float HitRadius => _owner?.FeedbackRadius ?? 0f;
    public float MaxHP => _owner?.MaxHp ?? 0f;
    public float CurrentHp => _owner?.Hp ?? 0f;
    public bool Invincible => _owner == null || !_owner.Hittable;
    public ulong TargetId => _owner?.GetInstanceId() ?? GetInstanceId();
    public float TakeHit(HitInfo hit, Vector2 sourcePos) => _owner?.Receive(hit, sourcePos, _owner.ClosestPoint(sourcePos)) ?? 0f;
    public void SetBurning(float duration) => _owner?.SetBurning(duration);
    public void ApplyTrapped(float duration) { }
    public void AddImpulse(Vector2 impulse) { }
    public void Execute() => _owner?.CutDown();
    public void SetContinuousExternalVelocity(string source, Vector2 velocity) { }
    public void ClearContinuousExternalVelocity(string source) { }
    public void SetMoveSpeedScale(string source, float scale) { }
    public void SetJumpHeightScale(string source, float scale) { }
    public void SetSilenced(string source, bool on) => _owner?.SetSilenced(source, on);
    public void SetSightLimit(string source, float metres) => _owner?.SetSightLimit(source, metres);
    public void ClearSightLimit(string source) => _owner?.ClearSightLimit(source);
}
