using System;
using System.Collections.Generic;
using System.Globalization;

namespace Fableland.Data;

/// <summary>Which way a haunted vine grows from its root (KingdomOfHorror.gdd §5.2).</summary>
public enum GrowDirection
{
    Up,
    Down,
    Left,
    Right,
}

/// <summary>Which of its file's three speeds a vine grows at (<see cref="VineGrowthNumbers"/>).</summary>
public enum GrowthSpeed
{
    Slow,
    Medium,
    Fast,
}

/// <summary>
/// One obstacle as a map sets it (KingdomOfHorror.gdd §5.2, §7.2): its direction, full length,
/// thickness, speed and whether it is grown when the fight opens. The map stores these as a placed
/// object's props (<see cref="ToProps"/>: <c>direction</c>, <c>lengthM</c>, <c>thicknessM</c>,
/// <c>speed</c>, <c>grown</c>); the editor's ⚙, the Vine Zone and the castle's builder write them;
/// the obstacle reads them clamped to its file's limits. Pure C#: the root is the object's pivot,
/// the middle of the vine's base, on the surface it grows from.
/// </summary>
public sealed record ObstacleSpec
{
    public const string DirectionKey = "direction";
    public const string LengthKey = "lengthM";
    public const string ThicknessKey = "thicknessM";
    public const string SpeedKey = "speed";
    public const string GrownKey = "grown";

    /// <summary>The prop names, in the order the editor shows them.</summary>
    public static readonly string[] Keys = { DirectionKey, LengthKey, ThicknessKey, SpeedKey, GrownKey };

    public GrowDirection Direction { get; init; } = GrowDirection.Up;
    public float LengthM { get; init; }
    public float ThicknessM { get; init; }
    public GrowthSpeed Speed { get; init; } = GrowthSpeed.Medium;
    public bool Grown { get; init; }

    /// <summary>The settings <paramref name="props"/> give, each missing or unreadable one from
    /// <paramref name="fallback"/>.</summary>
    public static ObstacleSpec FromProps(Func<string, string> props, ObstacleSpec fallback)
    {
        fallback ??= new ObstacleSpec();
        return new ObstacleSpec
        {
            Direction = Enum.TryParse(props?.Invoke(DirectionKey), true, out GrowDirection d) ? d : fallback.Direction,
            LengthM = Number(props?.Invoke(LengthKey), fallback.LengthM),
            ThicknessM = Number(props?.Invoke(ThicknessKey), fallback.ThicknessM),
            Speed = Enum.TryParse(props?.Invoke(SpeedKey), true, out GrowthSpeed s) ? s : fallback.Speed,
            Grown = bool.TryParse(props?.Invoke(GrownKey), out bool g) ? g : fallback.Grown,
        };
    }

    public static ObstacleSpec FromProps(IReadOnlyDictionary<string, string> props, ObstacleSpec fallback) =>
        FromProps(key => props != null && props.TryGetValue(key, out string v) ? v : null, fallback);

    /// <summary>The props a map stores for these settings (camelCase words, metres).</summary>
    public Dictionary<string, string> ToProps() => new(StringComparer.Ordinal)
    {
        [DirectionKey] = Word(Direction.ToString()),
        [LengthKey] = LengthM.ToString("0.##", CultureInfo.InvariantCulture),
        [ThicknessKey] = ThicknessM.ToString("0.##", CultureInfo.InvariantCulture),
        [SpeedKey] = Word(Speed.ToString()),
        [GrownKey] = Grown ? "true" : "false",
    };

    /// <summary>A unit step along the direction, +y down: (0, -1) for up.</summary>
    public static (float X, float Y) Step(GrowDirection direction) => direction switch
    {
        GrowDirection.Up => (0f, -1f),
        GrowDirection.Down => (0f, 1f),
        GrowDirection.Left => (-1f, 0f),
        _ => (1f, 0f),
    };

    /// <summary>The box a body of <paramref name="length"/> by <paramref name="thickness"/> fills,
    /// from the root (any unit, +y down): (x0, y0, x1, y1).</summary>
    public static (float X0, float Y0, float X1, float Y1) Box(GrowDirection direction, float length, float thickness)
    {
        float half = thickness * 0.5f;
        return direction switch
        {
            GrowDirection.Up => (-half, -length, half, 0f),
            GrowDirection.Down => (-half, 0f, half, length),
            GrowDirection.Left => (-length, -half, 0f, half),
            _ => (0f, -half, length, half),
        };
    }

    /// <summary>This vine's box at full length, in metres from its root.</summary>
    public (float X0, float Y0, float X1, float Y1) Box() => Box(Direction, LengthM, ThicknessM);

    private static float Number(string text, float fallback) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v) ? v : fallback;

    private static string Word(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
