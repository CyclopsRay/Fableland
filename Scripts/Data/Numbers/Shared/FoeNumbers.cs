using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// A foe's body (T60 §3, a foe file's <c>body</c>): what <c>BaseFoe</c> plays with before the
/// foe's own class adds its sight and skills. HP and damage are at level 1, before defence;
/// <c>Shared/FoeLevels.json</c> scales them. Metres and seconds.
/// </summary>
public sealed class FoeBodyNumbers : IValidated
{
    public required float Hp { get; init; }
    /// <summary>The base its contact blow and its skills scale from (× the level's attack).</summary>
    public required float Damage { get; init; }
    /// <summary>Top walking or flying speed at level 1 (× the level's speed).</summary>
    public required float MoveSpeedMps { get; init; }
    /// <summary>The circle another side's blow must touch.</summary>
    public required float HitRadiusM { get; init; }
    /// <summary>How fast a knockback dies away.</summary>
    public required float ExternalDampingMps2 { get; init; }
    /// <summary>What burning costs it each second.</summary>
    public required float BurnDamagePerSec { get; init; }
    /// <summary>Its contact blow: whether it has one, and how it lands.</summary>
    public required FoeContactNumbers Contact { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Hp <= 0f) yield return $"body.hp {Hp} must be above 0";
        if (HitRadiusM <= 0f) yield return $"body.hitRadiusM {HitRadiusM} must be above 0";
    }
}

public sealed class FoeContactNumbers
{
    public required bool Deals { get; init; }
    /// <summary>How close the player's centre must come to its centre.</summary>
    public required float RangeM { get; init; }
    public required float CooldownSec { get; init; }
    public required float KnockbackMps { get; init; }
    public required float StunSec { get; init; }
}

/// <summary>A foe's numeric file: its <c>body</c>; the foe's own type adds <c>sight</c>,
/// <c>skill1</c>, <c>skill2</c> and any part it needs (T60 §3). When a skill unlocks is
/// <c>Shared/FoeLevels.json</c>'s, never the foe's.</summary>
public abstract class FoeNumbers : BalanceFile, IValidated
{
    public required FoeBodyNumbers Body { get; init; }

    public virtual IEnumerable<string> Validate() => Body.Validate();
}
