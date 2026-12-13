namespace Fableland.Obstacles;

using System;
using System.Collections.Generic;
using Fableland.Data;

/// <summary>
/// The bodies of the haunted vine's family (KingdomOfHorror.gdd §5.2a): which class is which plant of
/// <see cref="HauntedVineFamily"/>, and the body a map's vine gets. The length decides
/// (<see cref="For"/>): whoever lays a vine from a map's settings (the map's behaviour, a check, a
/// dev scene) asks here and never names a class, so a placed vine and a Vine Zone's are always the
/// plant that fits their length.
/// </summary>
public static class HauntedVines
{
    private static readonly Dictionary<string, (Type Class, Func<HauntedVine> Make)> Bodies = new(StringComparer.Ordinal)
    {
        [HauntedVineFamily.Bush.Id] = (typeof(HauntedBush), () => new HauntedBush()),
        [HauntedVineFamily.Briar.Id] = (typeof(HauntedBriar), () => new HauntedBriar()),
        [HauntedVineFamily.Vine.Id] = (typeof(HauntedVine), () => new HauntedVine()),
        [HauntedVineFamily.GreatVine.Id] = (typeof(HauntedGreatVine), () => new HauntedGreatVine()),
    };

    /// <summary>A new body of the plant a vine of these settings is. Configure it with the same
    /// settings before AddChild, as any obstacle: it holds the length to its own plant's span,
    /// which a length inside the family's span always is in.</summary>
    public static HauntedVine For(ObstacleSpec spec) => Make(HauntedVineFamily.For(HauntedVineFamily.Clamp(spec ?? new ObstacleSpec()).LengthM));

    /// <summary>A new body of this plant.</summary>
    public static HauntedVine Make(VinePlant plant) =>
        Bodies.TryGetValue(plant?.Id ?? "", out (Type Class, Func<HauntedVine> Make) body) ? body.Make() : new HauntedVine();

    /// <summary>The class of this plant's body.</summary>
    public static Type ClassOf(VinePlant plant) =>
        Bodies.TryGetValue(plant?.Id ?? "", out (Type Class, Func<HauntedVine> Make) body) ? body.Class : null;
}
