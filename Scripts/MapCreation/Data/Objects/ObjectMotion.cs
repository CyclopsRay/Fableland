namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// MapObjects.gdd §7 — a motion is a PURE FUNCTION OF FIGHT TIME: no physics integration, no
/// randomness, so a seed replays it, a paused fight freezes it, and a check can ask "where is it
/// at 3.2 s?". <see cref="Pose"/> answers that as a frame relative to the moved thing's rest
/// place (turn about its pivot, or an offset from it). Pure C#.
///
/// Two motions take a different clock or add a look: a STRUCK pendulum (<see cref="IsStruck"/>)
/// is posed by the seconds since its object was struck (the runtime keeps that time; here, t is
/// it, so a pure caller sees it struck at 0), and a flicker's <see cref="Stretch"/> scales the
/// art only.
/// </summary>
public static class ObjectMotion
{
    public const string Rotate = "rotate";
    public const string Pendulum = "pendulum";
    public const string Bob = "bob";
    public const string Path = "path";

    /// <summary>A flame's flicker or a jet's surge: a sway (<see cref="MotionDef.AmplitudeDeg"/>) and
    /// an art-only stretch (<see cref="MotionDef.Stretch"/>), both on <see cref="MotionDef.PeriodSec"/>.</summary>
    public const string Flicker = "flicker";

    public static readonly string[] All = { Rotate, Pendulum, Bob, Path, Flicker };

    public static bool IsKnown(string type) => Array.IndexOf(All, type) >= 0;

    /// <summary>Where a moved thing is at <paramref name="t"/> seconds, relative to its rest place.</summary>
    public static ObjectFrame Pose(MotionDef m, double t)
    {
        if (m == null) return ObjectFrame.Identity;
        switch (m.Type)
        {
            case Rotate:
                return new ObjectFrame(MapPoint.Zero, Wrap(m.PhaseDeg + m.DegPerSec * t), false);
            case Pendulum:
            {
                if (m.PeriodSec <= 0f) return ObjectFrame.Identity;
                double a = 2.0 * Math.PI * (t / m.PeriodSec + m.Phase);
                double amplitude = m.AmplitudeDeg;
                if (m.SettleSec > 0f)
                {
                    // Struck: t is the time since the strike; it dies away to rest at SettleSec.
                    if (t < 0 || t >= m.SettleSec) return ObjectFrame.Identity;
                    double left = 1.0 - t / m.SettleSec;
                    amplitude *= left * left;
                }
                return new ObjectFrame(MapPoint.Zero, (float)(amplitude * Math.Sin(a)), false);
            }
            case Flicker:
            {
                if (m.PeriodSec <= 0f) return ObjectFrame.Identity;
                double a = 2.0 * Math.PI * (t / m.PeriodSec + m.Phase);
                return new ObjectFrame(MapPoint.Zero, (float)(m.AmplitudeDeg * Math.Sin(a)), false);
            }
            case Bob:
            {
                if (m.PeriodSec <= 0f || m.Amplitude is not { Length: >= 2 }) return ObjectFrame.Identity;
                double a = 2.0 * Math.PI * (t / m.PeriodSec + m.Phase);
                float s = (float)Math.Sin(a);
                return new ObjectFrame(new MapPoint(m.Amplitude[0] * s, m.Amplitude[1] * s), 0f, false);
            }
            case Path:
            {
                MapPoint p = PathPoint(m, t);
                if (m.Axis == "x") p = new MapPoint(p.X, 0f);
                else if (m.Axis == "y") p = new MapPoint(0f, p.Y);
                return new ObjectFrame(p, 0f, false);
            }
            default:
                return ObjectFrame.Identity;
        }
    }

    /// <summary>Velocity of a point fixed in the moved frame (px/s, in the frame the motion is
    /// given in), by the exact derivative where there is one: ω × r for a turn, the slope of the
    /// curve otherwise. What a soft volume gives a body inside it (§7).</summary>
    public static MapPoint VelocityAt(MotionDef m, double t, MapPoint localPoint)
    {
        const double h = 1.0 / 240.0;   // central difference, exact enough for a carry
        ObjectFrame a = Pose(m, t - h), b = Pose(m, t + h);
        MapPoint pa = a.Apply(localPoint), pb = b.Apply(localPoint);
        return (pb - pa) * (float)(1.0 / (2.0 * h));
    }

    /// <summary>A flicker's stretch of the art along the part's own y about its pivot at t (1 = none;
    /// every other motion is 1). A look: colliders and sockets are posed by <see cref="Pose"/> alone.</summary>
    public static float Stretch(MotionDef m, double t)
    {
        if (m == null || m.Type != Flicker || m.PeriodSec <= 0f || m.Stretch == 0f) return 1f;
        double a = 2.0 * Math.PI * (t / m.PeriodSec + m.Phase);
        return (float)(1.0 + m.Stretch * Math.Sin(a));
    }

    /// <summary>A motion posed by the time since its object was struck (a rung bell), not by the
    /// fight clock: at rest until then (<see cref="MotionDef.SettleSec"/>).</summary>
    public static bool IsStruck(MotionDef m) => m != null && m.Type == Pendulum && m.SettleSec > 0f;

    /// <summary>What is wrong with a motion, for the registry (§13); empty when it is well-formed.</summary>
    public static List<string> Problems(MotionDef m)
    {
        var problems = new List<string>();
        if (m == null) return problems;
        if (!IsKnown(m.Type)) { problems.Add($"unknown motion '{m.Type}'"); return problems; }
        if (m.Axis != null && (m.Type != Path || (m.Axis != "x" && m.Axis != "y")))
            problems.Add($"a {m.Type} motion's axis '{m.Axis}': only a path takes one, x or y");
        if (m.Follows != null)
        {
            // A follower takes its leader's numbers (CopyMotion.Part): whether its leader is beside it,
            // moves on the clock and is of its type is the registry's to say.
            if (m.Follows.Length == 0 || m.Follows.Contains('/'))
                problems.Add($"follows '{m.Follows}': name a part beside this one");
            if (m.DegPerSec != 0f || m.PhaseDeg != 0f || m.AmplitudeDeg != 0f || m.PeriodSec != 0f || m.Phase != 0f ||
                m.Amplitude != null || m.Points != null || m.Speed != 0f || m.Mode != null || m.HoldSec != 0f ||
                m.Easing != null || m.SettleSec != 0f || m.Stretch != 0f)
                problems.Add($"a motion that follows '{m.Follows}' takes its leader's numbers: give only its type and axis");
            return problems;
        }
        if (m.SettleSec != 0f && (m.Type != Pendulum || m.SettleSec < 0f))
            problems.Add($"a {m.Type} motion's settleSec {m.SettleSec}: only a pendulum is struck, for a positive time");
        if (m.Stretch != 0f && (m.Type != Flicker || m.Stretch < 0f || m.Stretch > 0.5f))
            problems.Add($"a {m.Type} motion's stretch {m.Stretch}: only a flicker stretches, by 0 to 0.5");
        if (m.Type is Pendulum or Bob or Flicker && m.PeriodSec <= 0f)
            problems.Add($"a {m.Type} motion needs a positive periodSec");
        if (m.Type == Path && ColliderSampling.PointsOf(m.Points).Length < 2)
            problems.Add("a path needs at least two points");
        return problems;
    }

    /// <summary>The period of a motion in seconds, or 0 when it has none (a struck swing: the
    /// time it takes to settle).</summary>
    public static double PeriodOf(MotionDef m)
    {
        if (m == null) return 0;
        switch (m.Type)
        {
            case Rotate: return m.DegPerSec == 0f ? 0 : 360.0 / Math.Abs(m.DegPerSec);
            case Pendulum: return IsStruck(m) ? m.SettleSec : Math.Max(0f, m.PeriodSec);
            case Bob:
            case Flicker: return Math.Max(0f, m.PeriodSec);
            case Path:
            {
                (double travel, int legs) = PathTravel(m);
                return travel <= 0 ? 0 : travel + legs * Math.Max(0f, m.HoldSec);
            }
            default: return 0;
        }
    }

    private static float Wrap(double degrees)
    {
        double d = degrees % 360.0;
        if (d < 0) d += 360.0;
        return (float)d;
    }

    /// <summary>Seconds spent moving per cycle and the number of stops (legs) in it.</summary>
    private static (double Travel, int Legs) PathTravel(MotionDef m)
    {
        MapPoint[] pts = ColliderSampling.PointsOf(m.Points);
        if (pts.Length < 2) return (0, 0);
        bool pingpong = m.Mode == "pingpong";
        double length = 0;
        for (int i = 1; i < pts.Length; i++) length += pts[i].DistanceTo(pts[i - 1]);
        if (!pingpong) length += pts[^1].DistanceTo(pts[0]);
        else length *= 2;
        int legs = pingpong ? (pts.Length - 1) * 2 : pts.Length;
        double holdTotal = legs * Math.Max(0f, m.HoldSec);
        double travel = m.PeriodSec > 0f ? Math.Max(0.0, m.PeriodSec - holdTotal)
                      : m.Speed > 0f ? length / m.Speed : 0;
        return (travel, legs);
    }

    private static MapPoint PathPoint(MotionDef m, double t)
    {
        MapPoint[] pts = ColliderSampling.PointsOf(m.Points);
        if (pts.Length == 0) return MapPoint.Zero;
        if (pts.Length == 1) return pts[0];
        bool pingpong = m.Mode == "pingpong";
        var stops = new List<MapPoint>(pts);
        if (pingpong) for (int i = pts.Length - 2; i >= 1; i--) stops.Add(pts[i]);
        int legs = stops.Count;   // a loop returns to stops[0] after the last
        (double travel, _) = PathTravel(m);
        if (travel <= 0) return pts[0];

        double hold = Math.Max(0f, m.HoldSec);
        var legLength = new double[legs];
        double total = 0;
        for (int i = 0; i < legs; i++) { legLength[i] = stops[(i + 1) % legs].DistanceTo(stops[i]); total += legLength[i]; }
        double cycle = travel + legs * hold;
        double at = ((m.Phase * cycle + t) % cycle + cycle) % cycle;

        for (int i = 0; i < legs; i++)
        {
            if (at < hold) return stops[i];
            at -= hold;
            double legTime = total <= 0 ? 0 : travel * legLength[i] / total;
            if (at < legTime)
            {
                double u = legTime <= 0 ? 1 : at / legTime;
                if (m.Easing == "smooth") u = u * u * (3 - 2 * u);
                MapPoint a = stops[i], b = stops[(i + 1) % legs];
                return a + (b - a) * (float)u;
            }
            at -= legTime;
        }
        return stops[0];
    }

    /// <summary>Headless guard: the motions are functions of time and repeat on their period.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add(what); }
        static bool Near(MapPoint a, MapPoint b) => a.DistanceTo(b) < 0.05f;

        var sails = new MotionDef { Type = Rotate, DegPerSec = -20f };
        Check(Math.Abs(Pose(sails, 4.5).RotDeg - 270f) < 0.001f, "a −20°/s rotation is at 270° after 4.5 s");
        Check(Math.Abs(PeriodOf(sails) - 18.0) < 1e-9, "a 20°/s rotation repeats every 18 s");
        MapPoint tip = new(0f, -832f);
        MapPoint v = VelocityAt(sails, 1.0, tip);
        float expected = 832f * 20f * MathF.PI / 180f;
        Check(Math.Abs(v.Length - expected) < 0.5f, $"a sail tip moves at ω·r ({expected:0.#} px/s), measured {v.Length:0.#}");

        var bob = new MotionDef { Type = Bob, Amplitude = new[] { 0f, 12f }, PeriodSec = 4f };
        Check(Near(Pose(bob, 1.0).Origin, new MapPoint(0f, 12f)) && Near(Pose(bob, 5.0).Origin, Pose(bob, 1.0).Origin), "a bob peaks at a quarter period and repeats");

        var net = new MotionDef { Type = Path, Points = new[] { new[] { 0f, 0f }, new[] { 640f, 0f } }, PeriodSec = 10f, HoldSec = 1f, Mode = "pingpong" };
        Check(Near(Pose(net, 0.5).Origin, MapPoint.Zero), "a path holds at its first stop");
        Check(Near(Pose(net, 5.5).Origin, new MapPoint(640f, 0f)), "a ping-pong path holds at its far stop");
        Check(Near(Pose(net, 3.0).Origin, new MapPoint(320f, 0f)), "a path moves evenly between stops");
        Check(Near(Pose(net, 13.0).Origin, Pose(net, 3.0).Origin), "a path repeats on its period");

        // The crane: a load lifted, carried and lowered; its trolley takes the same path on x only.
        var load = new MotionDef { Type = Path, Points = new[] { new[] { -247f, 149f }, new[] { -247f, -133f }, new[] { 0f, -133f }, new[] { 0f, 331f } },
                                   PeriodSec = 14f, HoldSec = 1.5f, Mode = "pingpong", Easing = "smooth" };
        var trolley = new MotionDef { Type = Path, Points = load.Points, PeriodSec = 14f, HoldSec = 1.5f, Mode = "pingpong", Easing = "smooth", Axis = "x" };
        bool over = true, level = true;
        for (double s = 0; s < 14.0; s += 0.1)
        {
            over &= Math.Abs(Pose(trolley, s).Origin.X - Pose(load, s).Origin.X) < 0.01f;
            level &= Pose(trolley, s).Origin.Y == 0f;
        }
        Check(over && level, "a trolley on axis x stays over its load and on its rail at every instant");
        Check(Math.Abs(Pose(load, 4.0).Origin.Y - Pose(load, 0.5).Origin.Y) > 100f, "the crane's load leaves its first stop");

        // The bell: struck, it swings and settles; never struck (t < 0), it rests.
        var bell = new MotionDef { Type = Pendulum, AmplitudeDeg = 18f, PeriodSec = 0.8f, SettleSec = 2f };
        Check(IsStruck(bell) && Pose(bell, -1.0).RotDeg == 0f && Pose(bell, 2.0).RotDeg == 0f && Pose(bell, 5.0).RotDeg == 0f,
            "a struck swing rests before its strike and after it settles");
        Check(Math.Abs(Pose(bell, 0.2).RotDeg) > 10f && Math.Abs(Pose(bell, 1.8).RotDeg) < Math.Abs(Pose(bell, 0.2).RotDeg),
            "a struck swing swings out at once and dies away");

        // The flame: it flickers (a look) and sways, at rest at 0.
        var flame = new MotionDef { Type = Flicker, AmplitudeDeg = 3f, Stretch = 0.1f, PeriodSec = 0.6f };
        Check(Stretch(flame, 0) == 1f && Math.Abs(Stretch(flame, 0.15) - 1.1f) < 1e-4f && Math.Abs(Stretch(flame, 0.45) - 0.9f) < 1e-4f,
            "a flicker stretches its art by its share, on its period");
        Check(Math.Abs(Pose(flame, 0.15).RotDeg - 3f) < 1e-4f && Stretch(sails, 1.0) == 1f, "a flicker sways; other motions never stretch");
        Check(Problems(flame).Count == 0 && Problems(new MotionDef { Type = Bob, PeriodSec = 2f, Axis = "x" }).Count == 1 &&
              Problems(new MotionDef { Type = "swing" }).Count == 1, "motion problems: a well-formed flicker passes; an axis off a path and an unknown type fail");
        return failures;
    }
}
