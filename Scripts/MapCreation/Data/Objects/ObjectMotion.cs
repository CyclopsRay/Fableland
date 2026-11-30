namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// MapObjects.gdd §7 — a motion is a PURE FUNCTION OF FIGHT TIME: no physics integration, no
/// randomness, so a seed replays it, a paused fight freezes it, and a check can ask "where is it
/// at 3.2 s?". <see cref="Pose"/> answers that as a frame relative to the moved thing's rest
/// place (turn about its pivot, or an offset from it). Pure C#.
/// </summary>
public static class ObjectMotion
{
    public const string Rotate = "rotate";
    public const string Pendulum = "pendulum";
    public const string Bob = "bob";
    public const string Path = "path";

    public static readonly string[] All = { Rotate, Pendulum, Bob, Path };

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
                return new ObjectFrame(PathPoint(m, t), 0f, false);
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

    /// <summary>The period of a motion in seconds, or 0 when it has none.</summary>
    public static double PeriodOf(MotionDef m)
    {
        if (m == null) return 0;
        switch (m.Type)
        {
            case Rotate: return m.DegPerSec == 0f ? 0 : 360.0 / Math.Abs(m.DegPerSec);
            case Pendulum:
            case Bob: return Math.Max(0f, m.PeriodSec);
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
        return failures;
    }
}
