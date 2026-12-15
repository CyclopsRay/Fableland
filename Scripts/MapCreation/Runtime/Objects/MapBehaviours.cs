namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>What a behaviour is given: its object, its parameters (the kind's, with the placed
/// object's `Props` of the same name over them), and the nodes its object's colliders became.</summary>
public sealed class MapBehaviourContext
{
    public PlacedObject Object;
    public ObjectKind Kind;
    public BehaviourDef Def;
    public Node2D Physics;
    public Node2D Hazards;
    public string LogTag;

    /// <summary>The map's motion driver (null in a build without one): a behaviour strikes its
    /// object's struck parts through it (the bell swings when rung, MapObjects.gdd §7).</summary>
    public MapObjectMotion Motion;

    /// <summary>What the fight told the map (its foe level, a stream), or null outside a fight.</summary>
    public MapFight Fight;

    /// <summary>The map's liquids (Liquids.gdd), or null on a map with none: a behaviour that pours is a source there.</summary>
    public Fableland.Liquids.LiquidWorld Liquids;

    /// <summary>The object's root colliders (world, at rest) and the node each became.</summary>
    public readonly List<(SampledCollider Collider, Node Node)> Built = new();

    /// <summary>The shapes each root solid and one-way became (one body holds all of an object's
    /// one-ways, so a behaviour bound to one collider asks for its shapes).</summary>
    public readonly List<(SampledCollider Collider, CollisionShape2D Shape)> Shapes = new();

    public float Number(string key, float fallback)
    {
        if (Object.Props != null && Object.Props.TryGetValue(key, out string text) &&
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float own)) return own;
        return Def.Number(key, fallback);
    }

    public string Text(string key, string fallback) => Object.Prop(key) ?? Def.Text(key, fallback);

    /// <summary>The collider a behaviour acts through: `collider` (an index or a name) if given,
    /// else the first of <paramref name="roles"/>.</summary>
    public (SampledCollider Collider, Node Node)? Target(params string[] roles)
    {
        string which = Text("collider", null);
        if (which == null && Def.Params != null && Def.Params.TryGetValue("collider", out var e) && e.ValueKind == System.Text.Json.JsonValueKind.Number)
            which = e.GetInt32().ToString(CultureInfo.InvariantCulture);
        if (which != null)
        {
            if (int.TryParse(which, out int i))
            {
                SampledCollider c = i >= 0 && i < Kind.Colliders.Count ? FindByDef(Kind.Colliders[i]) : null;
                foreach (var b in Built) if (b.Collider == c || (c != null && b.Collider.Source == c.Source)) return b;
            }
            foreach (var b in Built) if (b.Collider.Source?.Name == which) return b;
        }
        foreach (string role in roles)
            foreach (var b in Built) if (b.Collider.Role == role) return b;
        return null;
    }

    private SampledCollider FindByDef(ColliderDef def)
    {
        foreach (var b in Built) if (b.Collider.Source == def) return b.Collider;
        return null;
    }

    /// <summary>The art host of this object (built by the visual pass), or null.</summary>
    public Node2D ArtHost(SceneTree tree)
    {
        foreach (Node n in tree.GetNodesInGroup(MapObjectArt.ObjectArtGroup))
            if (n is Node2D host && host.HasMeta(MapObjectPhysics.ObjectMeta) && host.GetMeta(MapObjectPhysics.ObjectMeta).AsString() == Object.Id)
                return host;
        return null;
    }
}

/// <summary>
/// MapObjects.gdd §8 — interactive behaviours, found by name from data (T20's registry: the
/// builders never switch on kinds). Each is a small node beside the object's physics.
/// `MapBehaviourTypes` (data) lists the names; a new behaviour is a class and a line here.
/// </summary>
public static class MapBehaviourRegistry
{
    private static readonly Dictionary<string, Func<MapBehaviourContext, Node>> Factories = new(StringComparer.Ordinal)
    {
        ["temporary"] = ctx => new TemporaryBehaviour(ctx),
        ["springboard"] = ctx => new SpringboardBehaviour(ctx),
        ["shake"] = ctx => new ShakeBehaviour(ctx),
        ["bell"] = ctx => new BellBehaviour(ctx),
        ["breakable"] = ctx => new BreakableBehaviour(ctx),
        ["hauntedVine"] = HauntedBehaviour.Vine,
        ["hauntedTree"] = HauntedBehaviour.Tree,
        [LavaDragonBehaviour.Type] = ctx => new LavaDragonBehaviour(ctx),
        [LavaTrapBehaviour.Type] = ctx => new LavaTrapBehaviour(ctx),
        [TrapPlateBehaviour.Type] = ctx => new TrapPlateBehaviour(ctx),
        [BambooRustleBehaviour.Type] = ctx => new BambooRustleBehaviour(ctx),
        [SpoutBehaviour.Type] = ctx => new SpoutBehaviour(ctx),
    };

    public static bool IsKnown(string type) => type != null && Factories.ContainsKey(type);

    public static Node Create(MapBehaviourContext ctx)
    {
        if (ctx?.Def == null || !Factories.TryGetValue(ctx.Def.Type, out var make))
        {
            GD.PushWarning($"[{ctx?.LogTag}] unknown behaviour '{ctx?.Def?.Type}' on '{ctx?.Object?.Id}'.");
            return null;
        }
        return make(ctx);
    }

    /// <summary>Every CharacterBody2D standing on (touching from above) one of <paramref name="bodies"/>.</summary>
    public static IEnumerable<CharacterBody2D> StandingOn(SceneTree tree, ICollection<Node> bodies, ICollection<Node> shapes = null)
    {
        foreach (string group in new[] { CombatTargets.PlayerGroup, CombatTargets.EnemyGroup })
            foreach (Node n in tree.GetNodesInGroup(group))
            {
                if (n is not CharacterBody2D body || !GodotObject.IsInstanceValid(body) || !body.IsOnFloor()) continue;
                for (int i = 0; i < body.GetSlideCollisionCount(); i++)
                {
                    KinematicCollision2D hit = body.GetSlideCollision(i);
                    if (hit.GetCollider() is not Node other || !bodies.Contains(other)) continue;
                    if (shapes != null && shapes.Count > 0 && !(hit.GetColliderShape() is Node shape && shapes.Contains(shape))) continue;
                    yield return body;
                    break;
                }
            }
    }
}

/// <summary>`temporary` (holdSec 1.5, reformSec 4) — a one-way that holds a body that long, then
/// lets it through and fades; back after reformSec. (The beach's clouds.)</summary>
public partial class TemporaryBehaviour : Node
{
    private readonly MapBehaviourContext _ctx;
    private readonly List<Node> _bodies = new();
    private readonly Dictionary<CollisionObject2D, uint> _layers = new();
    private float _hold, _reform;
    private double _held, _gone;
    public bool Solid { get; private set; } = true;

    public TemporaryBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_temporary";
        _hold = ctx.Number("holdSec", 1.5f);
        _reform = ctx.Number("reformSec", 4f);
        foreach (var b in ctx.Built)
            if (b.Collider.Role is ColliderRoles.OneWay or ColliderRoles.Solid && b.Node is CollisionObject2D body && !_bodies.Contains(body))
            {
                _bodies.Add(body);
                _layers[body] = body.CollisionLayer;
            }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Solid)
        {
            bool held = false;
            foreach (CharacterBody2D _ in MapBehaviourRegistry.StandingOn(GetTree(), _bodies)) { held = true; break; }
            _held = held || _held > 0 ? _held + delta : 0;
            if (_held >= _hold) SetSolid(false);
        }
        else
        {
            _gone += delta;
            if (_gone >= _reform) SetSolid(true);
        }
    }

    private void SetSolid(bool solid)
    {
        Solid = solid;
        _held = 0;
        _gone = 0;
        foreach ((CollisionObject2D body, uint layer) in _layers) body.CollisionLayer = solid ? layer : 0;
        if (_ctx.ArtHost(GetTree()) is Node2D art) art.Modulate = new Color(1f, 1f, 1f, solid ? 1f : 0.25f);
    }
}

/// <summary>`springboard` (launchM) — landing on it throws a fighter up to that height. (Awnings,
/// washing lines, the fountains' water.) A kind that names its `collider` bounces from that one
/// only (the awning stall's roof, not its counter); otherwise every one-way and solid it has.</summary>
public partial class SpringboardBehaviour : Node
{
    private readonly List<Node> _bodies = new();
    private readonly List<Node> _shapes = new();
    private readonly HashSet<ulong> _standing = new();
    public float LaunchM { get; }

    /// <summary>The bodies a landing on which throws (the checks read it).</summary>
    public IReadOnlyList<Node> Bodies => _bodies;

    public SpringboardBehaviour(MapBehaviourContext ctx)
    {
        Name = ctx.Object.Id + "_springboard";
        LaunchM = ctx.Number("launchM", 3f);
        bool named = ctx.Text("collider", null) != null ||
                     (ctx.Def.Params != null && ctx.Def.Params.ContainsKey("collider"));
        if (named && ctx.Target(ColliderRoles.OneWay, ColliderRoles.Solid) is { } target &&
            target.Collider.Role is ColliderRoles.OneWay or ColliderRoles.Solid && target.Node != null)
        {
            _bodies.Add(target.Node);
            foreach (var s in ctx.Shapes)
                if (s.Collider == target.Collider || (s.Collider.Source != null && s.Collider.Source == target.Collider.Source)) _shapes.Add(s.Shape);
            return;
        }
        foreach (var b in ctx.Built)
            if (b.Collider.Role is ColliderRoles.OneWay or ColliderRoles.Solid && !_bodies.Contains(b.Node)) _bodies.Add(b.Node);
    }

    /// <summary>The take-off speed that reaches <see cref="LaunchM"/> under the game's gravity.</summary>
    public float LaunchSpeed => Mathf.Sqrt(2f * Units.Gravity * Units.Px(LaunchM));

    public override void _PhysicsProcess(double delta)
    {
        var now = new HashSet<ulong>();
        foreach (CharacterBody2D body in MapBehaviourRegistry.StandingOn(GetTree(), _bodies, _shapes))
        {
            now.Add(body.GetInstanceId());
            if (_standing.Contains(body.GetInstanceId())) continue;   // a landing, not a stand
            if (body is CharacterController fighter) fighter.Launch(LaunchSpeed);
        }
        _standing.Clear();
        foreach (ulong id in now) _standing.Add(id);
    }
}

/// <summary>
/// The struck part of an interactive object: a foe-side combat target the fighters' attacks hit
/// (melee by radius, as every target), which hands each hit to its behaviour. It takes no damage
/// itself unless its behaviour says so (breakable).
/// </summary>
public partial class MapHitTarget : Area2D, ICombatTarget
{
    public Func<HitInfo, Vector2, float> OnHit;
    public float Radius = Units.Px(1f);
    public float Hp = 1f, Hp0 = 1f;
    public bool Gone;

    public override void _EnterTree() => AddToGroup(CombatTargets.EnemyGroup);

    public override void _Ready()
    {
        CollisionLayer = 0;
        SetCollisionLayerValue(Units.LayerFoes, true);
        CollisionMask = 0;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });
    }

    public CombatSide Side => CombatSide.Foe;
    public float HitRadius => Radius;
    public float MaxHP => Hp0;
    public float CurrentHp => Hp;
    public bool Invincible => Gone;
    public ulong TargetId => GetInstanceId();
    public float TakeHit(HitInfo hit, Vector2 sourcePos) => Gone || OnHit == null ? 0f : OnHit(hit, sourcePos);
    public void SetBurning(float duration) { }
    public void ApplyTrapped(float duration) { }
    public void AddImpulse(Vector2 impulse) { }
    public void Execute() { }
    public void SetContinuousExternalVelocity(string source, Vector2 velocity) { }
    public void ClearContinuousExternalVelocity(string source) { }
    public void SetMoveSpeedScale(string source, float scale) { }
    public void SetJumpHeightScale(string source, float scale) { }
    public void SetSilenced(string source, bool on) { }
    public void SetSightLimit(string source, float metres) { }
    public void ClearSightLimit(string source) { }

    /// <summary>A hit target over a collider's world bounds.</summary>
    public static MapHitTarget Over(SampledCollider c, string name)
    {
        var (minX, minY, maxX, maxY) = MapGeometry.Bounds(c.Outline());
        var t = new MapHitTarget
        {
            Name = name,
            Position = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f),
            Radius = Mathf.Max(Units.Px(0.5f), Mathf.Max(maxX - minX, maxY - minY) * 0.5f),
        };
        return t;
    }
}

/// <summary>`shake` (drop, count 3, cooldownSec 15, damage 12) — a hit on its trigger drops things
/// from its crown: falling fruit that hurts foes. (The orchard's trees.)</summary>
public partial class ShakeBehaviour : Node
{
    private readonly MapBehaviourContext _ctx;
    private double _cooldown;
    public int Drops { get; private set; }

    public ShakeBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_shake";
    }

    public override void _Ready()
    {
        var target = _ctx.Target(ColliderRoles.Trigger, ColliderRoles.Soft);
        if (target == null) return;
        MapHitTarget hit = MapHitTarget.Over(target.Value.Collider, _ctx.Object.Id + "_shake_target");
        hit.OnHit = (_, _) => { Shake(); return 0f; };
        _ctx.Physics.AddChild(hit);
    }

    public override void _PhysicsProcess(double delta) { if (_cooldown > 0) _cooldown -= delta; }

    public void Shake()
    {
        if (_cooldown > 0) return;
        _cooldown = _ctx.Number("cooldownSec", 15f);
        var crown = _ctx.Target(ColliderRoles.Soft, ColliderRoles.Trigger);
        if (crown == null) return;
        var (minX, minY, maxX, maxY) = MapGeometry.Bounds(crown.Value.Collider.Outline());
        int count = Math.Max(1, (int)_ctx.Number("count", 3f));
        for (int i = 0; i < count; i++)
        {
            // Spread evenly across the crown (no randomness: a seed replays the fight).
            float x = minX + (maxX - minX) * (i + 1f) / (count + 1f);
            var drop = new MapFallingDrop { Damage = _ctx.Number("damage", 12f), Position = new Vector2(x, (minY + maxY) * 0.5f) };
            (_ctx.Hazards ?? _ctx.Physics).AddChild(drop);
            Drops++;
        }
    }
}

/// <summary>A thing a shaken tree drops: it falls under the game's gravity, hurts the first foe it
/// touches, and is gone on the ground or after a few seconds.</summary>
public partial class MapFallingDrop : Area2D
{
    public float Damage = 12f;
    private Vector2 _velocity;
    private double _life = 4.0;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 0;
        SetCollisionMaskValue(Units.LayerFoes, true);
        SetCollisionMaskValue(Units.LayerGround, true);
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Units.Px(0.3f) } });
        BodyEntered += OnBody;
    }

    public override void _PhysicsProcess(double delta)
    {
        _velocity.Y += Units.Gravity * (float)delta;
        Position += _velocity * (float)delta;
        _life -= delta;
        if (_life <= 0) QueueFree();
        QueueRedraw();
    }

    private void OnBody(Node2D body)
    {
        if (body is ICombatTarget target && target.Side == CombatSide.Foe)
            target.TakeHit(new HitInfo { Damage = Damage, Knockback = new Vector2(0f, Units.Px(2f)) }, GlobalPosition);
        QueueFree();
    }

    public override void _Draw() => DrawCircle(Vector2.Zero, Units.Px(0.3f), new Color("D9483B"));
}

/// <summary>`bell` (radiusM 10, knockback 10, gullFleeSec 5, crabAggroRadiusM 20, cooldownSec 20) —
/// a hit rings it: foes within reach are knocked away, gulls lose sight of everyone for a while,
/// crabs within earshot turn on the ringer. (The bell tower.)</summary>
public partial class BellBehaviour : Node
{
    private readonly MapBehaviourContext _ctx;
    private double _cooldown;
    private readonly List<(ICombatTarget Gull, double Until)> _fleeing = new();
    private double _time;
    public int Rings { get; private set; }

    public BellBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_bell";
    }

    public override void _Ready()
    {
        var target = _ctx.Target(ColliderRoles.Trigger, ColliderRoles.Solid);
        if (target == null) return;
        MapHitTarget hit = MapHitTarget.Over(target.Value.Collider, _ctx.Object.Id + "_bell_target");
        hit.OnHit = (_, _) => { Ring(hit.GlobalPosition); return 0f; };
        _ctx.Physics.AddChild(hit);
    }

    public override void _PhysicsProcess(double delta)
    {
        _time += delta;
        if (_cooldown > 0) _cooldown -= delta;
        for (int i = _fleeing.Count - 1; i >= 0; i--)
        {
            if (_fleeing[i].Until > _time) continue;
            if (_fleeing[i].Gull is GodotObject g && GodotObject.IsInstanceValid(g)) _fleeing[i].Gull.ClearSightLimit("map.bell");
            _fleeing.RemoveAt(i);
        }
    }

    public void Ring(Vector2 at)
    {
        if (_cooldown > 0) return;
        _cooldown = _ctx.Number("cooldownSec", 20f);
        Rings++;
        _ctx.Motion?.Strike(_ctx.Object.Id);   // the bell part swings and settles
        float reach = Units.Px(_ctx.Number("radiusM", 10f)), earshot = Units.Px(_ctx.Number("crabAggroRadiusM", 20f));
        float push = Units.Px(_ctx.Number("knockback", 10f));
        foreach (ICombatTarget foe in new List<ICombatTarget>(CombatTargets.HostileTo(GetTree(), CombatSide.Player)))
        {
            if (foe is not BaseFoe body || !GodotObject.IsInstanceValid(body)) continue;
            float d = body.GlobalPosition.DistanceTo(at);
            if (d <= reach)
            {
                Vector2 away = (body.GlobalPosition - at).Normalized();
                if (away == Vector2.Zero) away = Vector2.Up;
                body.AddImpulse(away * push);
            }
            if (body is SeagullFoe && d <= reach)
            {
                body.SetSightLimit("map.bell", 0f);
                _fleeing.Add((body, _time + _ctx.Number("gullFleeSec", 5f)));
            }
            else if (body is CrabFoe && d <= earshot) body.Provoke();
        }
    }
}

/// <summary>`breakable` (hp 30) — a real object you can smash: its colliders and art go when its
/// hp is spent. (Sandcastles, crates; a destroy objective that is a real object.)</summary>
public partial class BreakableBehaviour : Node
{
    private readonly MapBehaviourContext _ctx;
    private MapHitTarget _target;
    public bool Broken { get; private set; }
    public event Action Destroyed;

    public BreakableBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_breakable";
    }

    public override void _Ready()
    {
        var target = _ctx.Target(ColliderRoles.Solid, ColliderRoles.Trigger, ColliderRoles.OneWay);
        if (target == null) return;
        _target = MapHitTarget.Over(target.Value.Collider, _ctx.Object.Id + "_break_target");
        _target.Hp = _target.Hp0 = _ctx.Number("hp", 30f);
        _target.OnHit = (hit, _) =>
        {
            float dealt = Mathf.Min(_target.Hp, Mathf.Max(0f, hit.Damage));
            _target.Hp -= dealt;
            if (_target.Hp <= 0f) Break();
            return dealt;
        };
        _ctx.Physics.AddChild(_target);
    }

    public void Break()
    {
        if (Broken) return;
        Broken = true;
        _target.Gone = true;
        foreach (var b in _ctx.Built) if (b.Node is Node n && GodotObject.IsInstanceValid(n)) n.QueueFree();
        _ctx.ArtHost(GetTree())?.QueueFree();
        _target.QueueFree();
        Destroyed?.Invoke();
    }
}
