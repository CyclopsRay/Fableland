using Godot;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>
/// What Cleopastar's basic attack is on the battlefield while she is inside her Duat
/// (Docs/Cleopastar.gdd v3, Q; the owner: "a straight line laser, defined only by a position and
/// an angle, through the WHOLE map without being blocked by anything; a short warning, then
/// massive damage"). From her way-out point along her aim to the map's edge: it warns for
/// its warning, then burns once along its whole length — every target hostile to her side within
/// its half width of the line (her file's <c>ult.laser</c>), through ground, platforms and bodies.
/// </summary>
public partial class CleoLaser : Node2D
{
    /// <summary>How long the burnt line stays drawn after it fires (presentation: it burns once).</summary>
    public const float BeamSeconds = 0.35f;
    /// <summary>With no map to stop at (a check's stage): this long.</summary>
    public const float FallbackLengthM = 120f;
    public const string CueOwner = CleoStar.CueOwner;

    public bool Fired { get; private set; }
    public int Hit { get; private set; }
    public float Age => _age;
    /// <summary>Her way-out point: where it was laid from.</summary>
    public Vector2 Origin => GlobalPosition;
    /// <summary>Both ways (round 2, the owner: "not only where she points to, but also the back"):
    /// the line runs from the map's edge behind her way-out point to the edge ahead of it.</summary>
    public Vector2 From => GlobalPosition - _direction * _backLength;
    public Vector2 To => GlobalPosition + _direction * _length;
    public Vector2 Direction => _direction;
    public float Length => _length + _backLength;

    /// <summary>Its numbers (her file's <c>ult.laser</c>: the warning; the half width, to which a
    /// target's hit circle adds; the damage — "massive (maybe 60–80?)" — times her damage multiplier
    /// when it fires; the knockback), handed in <see cref="Begin"/>. A laser laid without them reads
    /// Cleopastar's file.</summary>
    public CleoLaserNumbers Numbers => _n ??= Balance.Load<CleopastarNumbers>(CleopastarNumbers.Path).Ult.Laser;
    private CleoLaserNumbers _n;

    // ── State (pixo-rewind: Docs/_handoff/cleo.md) ──
    private CharacterController _credit;
    private CombatSide _side = CombatSide.Player;
    private Vector2 _direction = Vector2.Right;
    private float _length;
    private float _backLength;
    private float _damage;
    private float _age;
    private bool _begun;

    /// <summary>Lay it from <paramref name="origin"/> along <paramref name="direction"/> to the edge
    /// of <paramref name="main"/>. Call right after AddChild.</summary>
    public void Begin(CharacterController credit, CombatSide side, Vector2 origin, Vector2 direction, Rect2 main,
        float damageMultiplier, CleoLaserNumbers numbers = null)
    {
        if (numbers != null) _n = numbers;
        _credit = credit;
        _side = side;
        _direction = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector2.Right;
        _damage = Numbers.Damage * damageMultiplier;
        GlobalPosition = origin;
        ZIndex = CleoBlackhole.Z;
        ZAsRelative = false;
        _length = main.HasArea() ? RayLengthIn(origin, _direction, main) : Units.Px(FallbackLengthM);
        _backLength = main.HasArea() ? RayLengthIn(origin, -_direction, main) : Units.Px(FallbackLengthM);
        _begun = true;
        CueBus.EmitAt(CueOwner, "ult.laser.warn", origin, this, side, size: Units.Px(Numbers.HalfWidthM), magnitude: Numbers.WarnSec,
            direction: _direction, ownerClass: CueOwners.Fighter, extents: new Vector2(Length * 0.5f, Units.Px(Numbers.HalfWidthM)));
    }

    /// <summary>How far a ray from <paramref name="origin"/> runs before it leaves the map; 0 when it
    /// never crosses it. From outside the map it runs to where it leaves it again.</summary>
    public static float RayLengthIn(Vector2 origin, Vector2 direction, Rect2 main)
    {
        float tMin = 0f, tMax = float.MaxValue;
        for (int axis = 0; axis < 2; axis++)
        {
            float o = axis == 0 ? origin.X : origin.Y;
            float d = axis == 0 ? direction.X : direction.Y;
            float lo = axis == 0 ? main.Position.X : main.Position.Y;
            float hi = axis == 0 ? main.End.X : main.End.Y;
            if (Mathf.Abs(d) < 1e-6f)
            {
                if (o < lo || o > hi) return 0f;
                continue;
            }
            float t1 = (lo - o) / d, t2 = (hi - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return 0f;
        }
        return tMax;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_begun) return;
        _age += (float)delta;
        if (!Fired && _age >= Numbers.WarnSec) Fire();
        if (_age >= Numbers.WarnSec + BeamSeconds) QueueFree();
        QueueRedraw();
    }

    private void Fire()
    {
        Fired = true;
        Vector2 a = From, b = To;
        float half = Units.Px(Numbers.HalfWidthM);
        CharacterController credit = _credit != null && IsInstanceValid(_credit) ? _credit : null;
        var victims = new List<ICombatTarget>();
        foreach (ICombatTarget target in CombatTargets.HostileTo(GetTree(), _side)) victims.Add(target);
        foreach (ICombatTarget target in victims)
        {
            if (DistanceToSegment(target.GlobalPosition, a, b) - target.HitRadius > half) continue;
            HitInfo hit = new HitInfo(_damage, _direction * Units.Px(Numbers.KnockbackMps)).FromRanged(CueOwner, "ult.laser", credit);
            float dealt = target.TakeHit(hit, target.GlobalPosition - _direction * half);
            if (dealt > 0f) Hit++;
            if (dealt > 0f && credit != null) credit.ReportDamageDealt(dealt);
        }
        CueBus.EmitAt(CueOwner, "ult.laser.fire", GlobalPosition, this, _side, size: Length, magnitude: _damage, direction: _direction,
            ownerClass: CueOwners.Fighter, extents: new Vector2(Length * 0.5f, half));
    }

    public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSquared = ab.LengthSquared();
        if (lengthSquared < 1e-6f) return p.DistanceTo(a);
        float t = Mathf.Clamp((p - a).Dot(ab) / lengthSquared, 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    // ── Presentation ─────────────────────────────────────────────────────────────
    private static readonly Color WhiteHot = new("#fffdf4");
    private static readonly Color Gold = new("#fbe08a");
    private static readonly Color Teal = new("#35b3a8");
    private static readonly Color Warn = new("#ff5a6e");

    public override void _Draw()
    {
        if (!_begun || Length <= 0f) return;
        Vector2 end = _direction * _length;
        Vector2 back = -_direction * _backLength;
        Vector2 side = new(-_direction.Y, _direction.X);
        float half = Units.Px(Numbers.HalfWidthM);
        if (!Fired)
        {
            // The warning: the beam's edges, its axis dashed, pulsing faster as it nears; a star at
            // its source. Drawn thick enough to read at half scale too — she watches it from inside
            // her Duat, through its windows.
            float k = Mathf.Clamp(_age / Numbers.WarnSec, 0f, 1f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(_age * Mathf.Lerp(14f, 40f, k));
            DrawColoredPolygon(new[] { back + side * half, end + side * half, end - side * half, back - side * half }, new Color(Warn, 0.06f + 0.08f * k));
            Color edge = new(Warn, 0.35f + 0.45f * pulse);
            DrawLine(back + side * half, end + side * half, edge, Units.ViewPx(2.4f));
            DrawLine(back - side * half, end - side * half, edge, Units.ViewPx(2.4f));
            // Its axis dashed, running out from her way-out point both ways.
            float dash = Units.Px(1.2f);
            for (float d = (_age * Units.Px(30f)) % (dash * 2f); d < _length; d += dash * 2f)
                DrawLine(_direction * d, _direction * Mathf.Min(d + dash, _length), new Color(Gold, 0.5f + 0.4f * k), Units.ViewPx(3f));
            for (float d = (_age * Units.Px(30f)) % (dash * 2f); d < _backLength; d += dash * 2f)
                DrawLine(-_direction * d, -_direction * Mathf.Min(d + dash, _backLength), new Color(Gold, 0.5f + 0.4f * k), Units.ViewPx(3f));
            DrawCircle(Vector2.Zero, half * (0.6f + 0.4f * k), new Color(WhiteHot, 0.35f + 0.4f * pulse));
            DrawArc(Vector2.Zero, half * 1.4f, 0f, Mathf.Tau, 24, new Color(Teal, 0.7f), Units.ViewPx(1.5f));
            return;
        }
        // The beam: a white core inside gold, inside a teal haze, narrowing as it fades.
        float t = Mathf.Clamp((_age - Numbers.WarnSec) / BeamSeconds, 0f, 1f);
        float fade = 1f - t;
        float width = half * 2f * (1f - 0.6f * t);
        DrawLine(back, end, new Color(Teal, 0.35f * fade), width * 1.6f);
        DrawLine(back, end, new Color(Gold, 0.8f * fade), width);
        DrawLine(back, end, new Color(WhiteHot, fade), width * 0.4f);
        DrawCircle(Vector2.Zero, half * 1.3f * fade + Units.ViewPx(2f), new Color(WhiteHot, fade));
    }
}
