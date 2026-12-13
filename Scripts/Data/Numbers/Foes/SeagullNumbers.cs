using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Foes/Seagull.json</c>: the seagull (FOES.gdd §4), the aerial harasser. Its <c>body</c> is
/// <see cref="FoeBodyNumbers"/>; its dash unlocks by <c>Shared/FoeLevels.json</c>. Its poop is its
/// basic attack and drops from level 1 (a rule of its code, not a number).
/// </summary>
public sealed class SeagullNumbers : FoeNumbers
{
    public const string Path = "Foes/Seagull";

    public required SeagullSight Sight { get; init; }
    /// <summary>Where a new gull flies: its height above its nest.</summary>
    public required SeagullSpawn Spawn { get; init; }
    public required SeagullFlight Flight { get; init; }
    /// <summary>Skill 1, the poop.</summary>
    public required SeagullPoop Skill1 { get; init; }
    /// <summary>Skill 2, the dash.</summary>
    public required SeagullDash Skill2 { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Flight.TurnAccelDivisor <= 0f) yield return "flight.turnAccelDivisor must be above 0";
        if (Flight.TurnAwaySec <= 0f) yield return "flight.turnAwaySec must be above 0: a chasing gull that turned at once would press on the obstacle";
        if (Spawn.MinHeightM <= 0f || Spawn.MaxHeightM < Spawn.MinHeightM)
            yield return "spawn: the band is minHeightM above 0 and maxHeightM at or above it";
        if (Spawn.ApartM < 0f || Spawn.ClearanceM < 0f) yield return "spawn: apartM and clearanceM are 0 or more";
        if (Sight.ConeDeg <= 0f || Sight.ConeDeg > 360f || Sight.Improved.ConeDeg <= 0f || Sight.Improved.ConeDeg > 360f)
            yield return "sight: a cone is in (0, 360] degrees";
    }
}

/// <summary>A cone the way it last moved.</summary>
public sealed class SeagullSight
{
    public required float IntervalSec { get; init; }
    public required float RangeM { get; init; }
    /// <summary>The whole cone, centred on its facing.</summary>
    public required float ConeDeg { get; init; }
    public required SightCone Improved { get; init; }
}

public sealed class SightCone
{
    public required float RangeM { get; init; }
    public required float ConeDeg { get; init; }
}

/// <summary>The band a new gull's patrol height is drawn in, over its nest (FOES.gdd §4, Patrol;
/// <c>SeagullSky</c>).</summary>
public sealed class SeagullSpawn
{
    /// <summary>The band's foot and top over the nest, with open sky. Under a ceiling or the map's top
    /// the band slides down, as far as its foot stays the least height over the ground under the nest.</summary>
    public required float MinHeightM { get; init; }
    public required float MaxHeightM { get; init; }
    /// <summary>A new gull's height is at least this far from the height of every gull already
    /// flying, where the band allows; where it does not, as far from them as the band lets it be.
    /// Also how near another gull makes a place taken (across and in height), and how far beside it
    /// the new gull then starts. A gull's drawn size.</summary>
    public required float ApartM { get; init; }
    /// <summary>The air its centre keeps under a ceiling over its nest and under the map's top.</summary>
    public required float ClearanceM { get; init; }
}

public sealed class SeagullFlight
{
    /// <summary>Its turning acceleration is the player's ground acceleration ÷ this.</summary>
    public required float TurnAccelDivisor { get; init; }
    /// <summary>It turns back this far from where it was spawned (or at an obstacle, or at the map's edge).</summary>
    public required float PatrolReachM { get; init; }
    /// <summary>How hard it steers back to its height: each metre off is this many m/s back, up to its speed.</summary>
    public required float HeightReturnPerSec { get; init; }
    /// <summary>Chasing, a gull that touched an obstacle or the map's edge flies the other way this
    /// long before it steers at the player again.</summary>
    public required float TurnAwaySec { get; init; }
}

public sealed class SeagullPoop
{
    public required float CooldownSec { get; init; }
    /// <summary>At level 1, before defence: on a direct hit, and each tick of the puddle.</summary>
    public required float Damage { get; init; }
    /// <summary>It drops this far below the gull.</summary>
    public required float DropBelowM { get; init; }
    /// <summary>A poop that hits nothing is gone after this long.</summary>
    public required float LifetimeSec { get; init; }
    public required float KnockbackMps { get; init; }
    public required float StunSec { get; init; }
    /// <summary>The puddle it leaves on a surface: its size and how long it lingers.</summary>
    public required float PuddleWidthM { get; init; }
    public required float PuddleHeightM { get; init; }
    public required float LingerSec { get; init; }
}

public sealed class SeagullDash
{
    public required float CooldownSec { get; init; }
    /// <summary>It stops and shows red this long before it goes.</summary>
    public required float TelegraphSec { get; init; }
    public required float DurationSec { get; init; }
    public required float SpeedMps { get; init; }
    public required float Damage { get; init; }
    /// <summary>It hits the player within its hit radius plus this.</summary>
    public required float ReachM { get; init; }
    public required float KnockbackMps { get; init; }
    public required float StunSec { get; init; }
}
