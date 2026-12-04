using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Foes/Soul.json</c>: the soul (KingdomOfHorror.gdd §4), the Kingdom of Horror's foe. Its
/// <c>body</c> is <see cref="FoeBodyNumbers"/> (it has no body blow: its touch is the
/// <see cref="Haunt"/>); Last Breath and Burst unlock by <c>Shared/FoeLevels.json</c>, its chase at
/// <see cref="SoulSight.FromLevel"/> (the GDD's one number, §3).
/// </summary>
public sealed class SoulNumbers : FoeNumbers
{
    public const string Path = "Foes/Soul";

    /// <summary>Its basic attack, every level: a touch that hurts, stuns, and uses it up.</summary>
    public required SoulHaunt Haunt { get; init; }
    /// <summary>Its patrol: drifting about its haunt, the place it was spawned.</summary>
    public required SoulWander Wander { get; init; }
    /// <summary>Its aggro: straight at the player, through anything.</summary>
    public required SoulChase Chase { get; init; }
    public required SoulSight Sight { get; init; }
    /// <summary>The one blast both skills end in.</summary>
    public required SoulBlastNumbers Blast { get; init; }
    /// <summary>Skill 1, Last Breath: destroyed by an attack, it swells where it died, then bursts.</summary>
    public required SoulLastBreath Skill1 { get; init; }
    /// <summary>Skill 2, Burst: chasing and close to a player, it stops, swells, bursts.</summary>
    public required SoulBurst Skill2 { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Sight.FromLevel < 1) yield return $"sight.fromLevel {Sight.FromLevel} must be a level";
        if (Sight.RangeM <= 0f || Sight.Improved.RangeM <= 0f) yield return "sight: every circle must have a size";
        if (Sight.IntervalSec <= 0f) yield return "sight.intervalSec must be above 0";
        if (Wander.MaxSec < Wander.MinSec) yield return $"wander: maxSec {Wander.MaxSec} is below minSec {Wander.MinSec}";
        if (Wander.MinSec <= 0f) yield return "wander.minSec must be above 0";
        if (Blast.RadiusM <= 0f) yield return "blast.radiusM must be above 0";
    }
}

public sealed class SoulHaunt
{
    /// <summary>The stun it lays, through the fighter's own stun path (a shield against crowd
    /// control still works). Its damage is the body's (<c>body.damage</c> × the level's ATK).</summary>
    public required float StunSec { get; init; }
    /// <summary>Its shove, away from the soul (0: none).</summary>
    public required float KnockbackMps { get; init; }
}

public sealed class SoulWander
{
    /// <summary>It drifts to random points within this of its haunt.</summary>
    public required float RadiusM { get; init; }
    /// <summary>A new point every minSec to maxSec, whether or not it reached the last.</summary>
    public required float MinSec { get; init; }
    public required float MaxSec { get; init; }
}

public sealed class SoulChase
{
    /// <summary>The same at every level (the level scales only its wandering speed). Statuses and
    /// a skill's move-speed share still slow or quicken it, as they do any foe's flying.</summary>
    public required float SpeedMps { get; init; }
}

/// <summary>A circle around it that nothing blocks.</summary>
public sealed class SoulSight
{
    /// <summary>The level it starts to chase at.</summary>
    public required int FromLevel { get; init; }
    public required float IntervalSec { get; init; }
    public required float RangeM { get; init; }
    /// <summary>From the level of improved sight (<c>Shared/FoeLevels.json</c>).</summary>
    public required SightCircle Improved { get; init; }
}

public sealed class SightCircle
{
    public required float RangeM { get; init; }
}

public sealed class SoulBlastNumbers
{
    /// <summary>Its reach from the soul's centre; a body it touches is struck (its own radius counts).</summary>
    public required float RadiusM { get; init; }
    /// <summary>At level 1, before defence (× the level's ATK).</summary>
    public required float Damage { get; init; }
    public required float StunSec { get; init; }
    /// <summary>Its shove, away from the blast (0: none).</summary>
    public required float KnockbackMps { get; init; }
}

public sealed class SoulLastBreath
{
    /// <summary>How long it swells where it died before the blast.</summary>
    public required float SwellSec { get; init; }
}

public sealed class SoulBurst
{
    /// <summary>It bursts when the gap between its body and a player's is no more than this.</summary>
    public required float TriggerGapM { get; init; }
    /// <summary>How long it stops and swells, red, before the blast.</summary>
    public required float SwellSec { get; init; }
}
